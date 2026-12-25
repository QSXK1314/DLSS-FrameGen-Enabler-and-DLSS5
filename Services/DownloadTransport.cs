using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32.SafeHandles;

namespace DLSSFrameGenEnabler_WinUI3.Services;

public sealed class DownloadRequest
{
    public string Url { get; set; } = "";
    public string PartialPath { get; set; } = "";
    public long TotalBytes { get; set; }
    public string Sha256 { get; set; } = "";
    public string Proxy { get; set; } = "";
    public Action<long, long>? Progress { get; set; }
    public Action<string>? Log { get; set; }
}

internal sealed class DownloadCandidate
{
    public string Url { get; set; } = "";
    public bool SupportsRange { get; set; }
    public long TotalBytes { get; set; }
    public double BytesPerSecond { get; set; }
}

internal sealed class DownloadSegmentState
{
    public long Start { get; set; }
    public long End { get; set; }
    public long Done { get; set; }
}

internal sealed class DownloadMeta
{
    public string Url { get; set; } = "";
    public long TotalBytes { get; set; }
    public string Sha256 { get; set; } = "";
    public List<DownloadSegmentState> Segments { get; set; } = new List<DownloadSegmentState>();
}

internal sealed class SegmentFailure
{
    private Exception? _error;

    public Exception? Error => Volatile.Read(ref _error);

    public void Set(Exception error)
    {
        Interlocked.CompareExchange(ref _error, error, null);
    }
}

/// <summary>
/// 内置下载链路：多线程分段 Range 下载、GitHub 镜像测速回退、手动/系统代理支持。
/// </summary>
public static class DownloadTransport
{
    public const int SegmentConnections = 6;
    private const int ProbeSampleBytes = 128 * 1024;
    private const int SegmentBufferBytes = 256 * 1024;

    private static readonly string[] MirrorPrefixes =
    {
        "https://api.gitproxy.dev/github.com/",
        "https://gh-proxy.com/https://github.com/",
        "https://gh-proxy.org/https://github.com/"
    };

    public static string NormalizeProxy(string? raw)
    {
        string proxy = (raw ?? "").Trim();
        if (proxy.Length == 0)
        {
            return "";
        }
        if (proxy.IndexOf("://", StringComparison.Ordinal) < 0)
        {
            proxy = "http://" + proxy;
        }
        return proxy;
    }

    public static bool TryNormalizeProxy(string? raw, out string normalized)
    {
        normalized = NormalizeProxy(raw);
        if (normalized.Length == 0)
        {
            return true;
        }
        if (!Uri.TryCreate(normalized, UriKind.Absolute, out Uri? uri) || string.IsNullOrEmpty(uri.Host))
        {
            return false;
        }
        string scheme = uri.Scheme.ToLowerInvariant();
        if (scheme != "http" && scheme != "https" &&
            scheme != "socks4" && scheme != "socks4a" && scheme != "socks5")
        {
            return false;
        }
        return uri.Port > 0;
    }

    public static HttpClient CreateHttpClient(string? proxy, TimeSpan timeout)
    {
        SocketsHttpHandler handler = new SocketsHttpHandler
        {
            AutomaticDecompression = DecompressionMethods.None,
            AllowAutoRedirect = true,
            MaxAutomaticRedirections = 10,
            MaxConnectionsPerServer = 64,
            ConnectTimeout = TimeSpan.FromSeconds(15),
            PooledConnectionLifetime = TimeSpan.FromMinutes(5),
            PooledConnectionIdleTimeout = TimeSpan.FromMinutes(2)
        };

        string normalized = NormalizeProxy(proxy);
        if (normalized.Length > 0 &&
            TryNormalizeProxy(normalized, out string checkedProxy) &&
            Uri.TryCreate(checkedProxy, UriKind.Absolute, out Uri? proxyUri))
        {
            WebProxy webProxy = new WebProxy(proxyUri);
            if (!string.IsNullOrEmpty(proxyUri.UserInfo))
            {
                string[] parts = proxyUri.UserInfo.Split(':', 2);
                string user = Uri.UnescapeDataString(parts[0]);
                string pass = parts.Length > 1 ? Uri.UnescapeDataString(parts[1]) : "";
                webProxy.Credentials = new NetworkCredential(user, pass);
            }
            handler.Proxy = webProxy;
            handler.UseProxy = true;
        }
        else
        {
            try
            {
                handler.Proxy = HttpClient.DefaultProxy;
                handler.UseProxy = true;
            }
            catch
            {
            }
        }

        HttpClient client = new HttpClient(handler, disposeHandler: true)
        {
            Timeout = timeout
        };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("DLSSFrameGenEnabler-WebUI/1.60");
        return client;
    }

    public static List<string> GetCandidateUrls(string url)
    {
        List<string> list = new List<string>();
        string official = (url ?? "").Trim();
        if (official.Length == 0)
        {
            return list;
        }
        list.Add(official);
        const string githubPrefix = "https://github.com/";
        if (official.StartsWith(githubPrefix, StringComparison.OrdinalIgnoreCase))
        {
            string path = official.Substring(githubPrefix.Length);
            foreach (string prefix in MirrorPrefixes)
            {
                string candidate = prefix + path;
                if (!list.Contains(candidate, StringComparer.OrdinalIgnoreCase))
                {
                    list.Add(candidate);
                }
            }
        }
        return list;
    }

    public static async Task DownloadReleaseAsync(DownloadRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Url))
        {
            throw new ArgumentException("下载地址为空。", nameof(request));
        }
        if (string.IsNullOrWhiteSpace(request.PartialPath))
        {
            throw new ArgumentException("临时文件路径为空。", nameof(request));
        }

        string partialPath = request.PartialPath;
        string metaPath = partialPath + ".meta";
        DeleteFileQuiet(metaPath + ".tmp");

        // 1. 优先恢复上次暂停时保留下来的分段下载。
        DownloadMeta? resumeMeta = LoadMeta(metaPath, partialPath, request.TotalBytes);
        if (resumeMeta != null)
        {
            if (request.TotalBytes <= 0)
            {
                request.TotalBytes = resumeMeta.TotalBytes;
            }
            if (string.IsNullOrEmpty(request.Sha256))
            {
                request.Sha256 = resumeMeta.Sha256;
            }
            request.Log?.Invoke("Resuming segmented download: " + SumDone(resumeMeta) + "/" + resumeMeta.TotalBytes + " bytes");
            try
            {
                await RunSegmentedAsync(request, resumeMeta, cancellationToken).ConfigureAwait(false);
                return;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                request.Log?.Invoke("Segmented resume failed: " + ex.Message);
                DeleteFileQuiet(partialPath);
                DeleteFileQuiet(metaPath);
            }
        }
        else if (File.Exists(metaPath))
        {
            DeleteFileQuiet(metaPath);
            DeleteFileQuiet(partialPath);
        }

        // 2. 并行测速官方地址和镜像，选最快的可用节点。
        request.Log?.Invoke("Probing download nodes...");
        List<string> urls = GetCandidateUrls(request.Url);
        List<DownloadCandidate> candidates = await ProbeCandidatesAsync(
            urls, request.TotalBytes, request.Proxy, cancellationToken).ConfigureAwait(false);
        if (candidates.Count == 0)
        {
            throw new IOException("无法连接任何下载节点，请检查网络或代理设置。");
        }
        request.Log?.Invoke("Download candidates: " + string.Join(" | ", candidates.Select(c =>
            $"{c.Url} ({(c.SupportsRange ? "range" : "single")}, {c.BytesPerSecond / 1024.0:0} KB/s)")));

        Exception? lastError = null;
        bool preserveSinglePartial = File.Exists(partialPath);
        for (int i = 0; i < candidates.Count; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            DownloadCandidate candidate = candidates[i];
            long total = candidate.TotalBytes > 0 ? candidate.TotalBytes : request.TotalBytes;
            if (total > 0)
            {
                request.TotalBytes = total;
            }
            int segmentCount = total > 0 ? GetSegmentCount(total) : 1;
            bool useSegmented = candidate.SupportsRange && total > 0 && segmentCount > 1;

            if (i > 0 || useSegmented)
            {
                DeleteFileQuiet(partialPath);
                DeleteFileQuiet(metaPath);
            }
            else if (!preserveSinglePartial)
            {
                DeleteFileQuiet(partialPath);
            }

            try
            {
                if (useSegmented)
                {
                    DownloadMeta meta = CreateMeta(candidate.Url, total, request.Sha256, segmentCount);
                    SaveMeta(metaPath, meta);
                    request.Log?.Invoke("Segmented download: " + candidate.Url + " x" + segmentCount);
                    await RunSegmentedAsync(request, meta, cancellationToken).ConfigureAwait(false);
                }
                else
                {
                    request.Log?.Invoke("Single-stream download: " + candidate.Url);
                    await RunSingleStreamAsync(request, candidate.Url, cancellationToken).ConfigureAwait(false);
                }
                return;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                lastError = ex;
                request.Log?.Invoke("Download node failed [" + candidate.Url + "]: " + ex.Message);
                DeleteFileQuiet(partialPath);
                DeleteFileQuiet(metaPath);
                request.Progress?.Invoke(0, request.TotalBytes);
            }
        }

        throw new IOException("所有下载节点均下载失败。", lastError);
    }

    private static int GetSegmentCount(long totalBytes)
    {
        if (totalBytes >= 32L * 1024 * 1024)
        {
            return SegmentConnections;
        }
        if (totalBytes >= 12L * 1024 * 1024)
        {
            return 4;
        }
        if (totalBytes >= 4L * 1024 * 1024)
        {
            return 2;
        }
        return 1;
    }

    private static DownloadMeta CreateMeta(string url, long totalBytes, string sha256, int segmentCount)
    {
        DownloadMeta meta = new DownloadMeta
        {
            Url = url,
            TotalBytes = totalBytes,
            Sha256 = sha256 ?? ""
        };
        long baseSize = totalBytes / segmentCount;
        long remainder = totalBytes % segmentCount;
        long start = 0;
        for (int i = 0; i < segmentCount; i++)
        {
            long length = baseSize + (i < remainder ? 1 : 0);
            long end = start + length - 1;
            meta.Segments.Add(new DownloadSegmentState { Start = start, End = end, Done = 0 });
            start = end + 1;
        }
        return meta;
    }

    private static DownloadMeta? LoadMeta(string metaPath, string partialPath, long expectedTotal)
    {
        if (!File.Exists(metaPath) || !File.Exists(partialPath))
        {
            return null;
        }
        try
        {
            DownloadMeta? meta = JsonSerializer.Deserialize<DownloadMeta>(File.ReadAllText(metaPath));
            if (meta == null || string.IsNullOrWhiteSpace(meta.Url) || meta.TotalBytes <= 0 ||
                meta.Segments == null || meta.Segments.Count < 2)
            {
                return null;
            }
            if (expectedTotal > 0 && meta.TotalBytes != expectedTotal)
            {
                return null;
            }
            if (new FileInfo(partialPath).Length != meta.TotalBytes)
            {
                return null;
            }
            long nextStart = 0;
            foreach (DownloadSegmentState segment in meta.Segments)
            {
                if (segment.Start != nextStart || segment.End < segment.Start)
                {
                    return null;
                }
                long length = segment.End - segment.Start + 1;
                if (segment.Done < 0 || segment.Done > length)
                {
                    return null;
                }
                nextStart = segment.End + 1;
            }
            return nextStart == meta.TotalBytes ? meta : null;
        }
        catch
        {
            return null;
        }
    }

    private static void SaveMeta(string metaPath, DownloadMeta meta)
    {
        try
        {
            lock (meta)
            {
                string json = JsonSerializer.Serialize(meta);
                string tmp = metaPath + ".tmp";
                File.WriteAllText(tmp, json);
                File.Move(tmp, metaPath, true);
            }
        }
        catch
        {
        }
    }

    private static long SumDone(DownloadMeta meta)
    {
        lock (meta)
        {
            long total = 0;
            foreach (DownloadSegmentState segment in meta.Segments)
            {
                total += segment.Done;
            }
            return total;
        }
    }

    private static async Task RunSegmentedAsync(DownloadRequest request, DownloadMeta meta, CancellationToken cancellationToken)
    {
        string partialPath = request.PartialPath;
        string metaPath = partialPath + ".meta";
        EnsurePartialFileLength(partialPath, meta.TotalBytes);
        SaveMeta(metaPath, meta);
        request.Progress?.Invoke(SumDone(meta), meta.TotalBytes);

        using SafeFileHandle handle = File.OpenHandle(
            partialPath, FileMode.Open, FileAccess.ReadWrite, FileShare.Read, FileOptions.Asynchronous);
        using HttpClient client = CreateHttpClient(request.Proxy, TimeSpan.FromMinutes(30));
        using CancellationTokenSource workerCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        SegmentFailure failure = new SegmentFailure();
        List<Task> workers = new List<Task>();
        foreach (DownloadSegmentState segment in meta.Segments)
        {
            long segmentLength = segment.End - segment.Start + 1;
            if (segment.Done >= segmentLength)
            {
                continue;
            }
            DownloadSegmentState localSegment = segment;
            workers.Add(Task.Run(
                () => RunSegmentWorkerAsync(client, handle, meta, localSegment, workerCts, failure, request.Log),
                CancellationToken.None));
        }
        if (workers.Count == 0)
        {
            DeleteFileQuiet(metaPath);
            request.Progress?.Invoke(meta.TotalBytes, meta.TotalBytes);
            return;
        }

        Task allWorkers = Task.WhenAll(workers);
        DateTime lastMetaSave = DateTime.UtcNow;
        while (!allWorkers.IsCompleted)
        {
            await Task.WhenAny(allWorkers, Task.Delay(200)).ConfigureAwait(false);
            if (cancellationToken.IsCancellationRequested)
            {
                workerCts.Cancel();
                break;
            }
            request.Progress?.Invoke(SumDone(meta), meta.TotalBytes);
            if ((DateTime.UtcNow - lastMetaSave).TotalSeconds >= 2)
            {
                lastMetaSave = DateTime.UtcNow;
                SaveMeta(metaPath, meta);
            }
        }

        if (cancellationToken.IsCancellationRequested)
        {
            workerCts.Cancel();
            try
            {
                await allWorkers.ConfigureAwait(false);
            }
            catch
            {
            }
            SaveMeta(metaPath, meta);
            throw new OperationCanceledException(cancellationToken);
        }

        try
        {
            await allWorkers.ConfigureAwait(false);
        }
        catch
        {
        }

        if (failure.Error != null)
        {
            SaveMeta(metaPath, meta);
            throw failure.Error;
        }

        long finalDone = SumDone(meta);
        request.Progress?.Invoke(finalDone, meta.TotalBytes);
        if (finalDone != meta.TotalBytes)
        {
            SaveMeta(metaPath, meta);
            throw new IOException("分段下载未完整完成。");
        }
        DeleteFileQuiet(metaPath);
    }

    private static async Task RunSegmentWorkerAsync(
        HttpClient client,
        SafeFileHandle handle,
        DownloadMeta meta,
        DownloadSegmentState segment,
        CancellationTokenSource workerCts,
        SegmentFailure failure,
        Action<string>? log)
    {
        long segmentLength = segment.End - segment.Start + 1;
        int attempts = 0;
        byte[] buffer = new byte[SegmentBufferBytes];
        while (!workerCts.IsCancellationRequested)
        {
            long done;
            lock (meta)
            {
                done = segment.Done;
            }
            if (done >= segmentLength)
            {
                return;
            }

            try
            {
                long rangeStart = segment.Start + done;
                using HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Get, meta.Url);
                request.Headers.Range = new RangeHeaderValue(rangeStart, segment.End);
                using HttpResponseMessage response = await client.SendAsync(
                    request, HttpCompletionOption.ResponseHeadersRead, workerCts.Token).ConfigureAwait(false);
                if (response.StatusCode != HttpStatusCode.PartialContent)
                {
                    throw new InvalidOperationException("下载节点不支持分段 Range（HTTP " + (int)response.StatusCode + "）。");
                }
                ContentRangeHeaderValue? range = response.Content.Headers.ContentRange;
                if (range == null || !range.From.HasValue || range.From.Value != rangeStart ||
                    !range.To.HasValue || range.To.Value > segment.End ||
                    (range.Length.HasValue && range.Length.Value != meta.TotalBytes))
                {
                    throw new IOException("下载节点返回了错误的 Content-Range。");
                }

                using Stream stream = await response.Content.ReadAsStreamAsync(workerCts.Token).ConfigureAwait(false);
                while (done < segmentLength)
                {
                    int want = (int)Math.Min(buffer.Length, segmentLength - done);
                    int read = await stream.ReadAsync(buffer.AsMemory(0, want), workerCts.Token).ConfigureAwait(false);
                    if (read <= 0)
                    {
                        break;
                    }
                    await RandomAccess.WriteAsync(
                        handle, buffer.AsMemory(0, read), segment.Start + done, workerCts.Token).ConfigureAwait(false);
                    done += read;
                    lock (meta)
                    {
                        segment.Done = done;
                    }
                }
                if (done < segmentLength)
                {
                    throw new IOException("下载连接提前断开。");
                }
                return;
            }
            catch (OperationCanceledException)
            {
                if (workerCts.IsCancellationRequested)
                {
                    return;
                }
                attempts++;
                if (attempts >= 4)
                {
                    failure.Set(new IOException("下载超时，重试次数已达上限。"));
                    workerCts.Cancel();
                    return;
                }
                try
                {
                    await Task.Delay(600 * attempts, workerCts.Token).ConfigureAwait(false);
                }
                catch
                {
                    return;
                }
            }
            catch (Exception ex)
            {
                if (workerCts.IsCancellationRequested)
                {
                    return;
                }
                attempts++;
                log?.Invoke("Segment retry " + attempts + " at " + done + ": " + ex.Message);
                if (attempts >= 4)
                {
                    failure.Set(ex);
                    workerCts.Cancel();
                    return;
                }
                try
                {
                    await Task.Delay(600 * attempts, workerCts.Token).ConfigureAwait(false);
                }
                catch
                {
                    return;
                }
            }
        }
    }

    private static async Task RunSingleStreamAsync(
        DownloadRequest request,
        string url,
        CancellationToken cancellationToken)
    {
        string partialPath = request.PartialPath;
        long existingBytes = 0;
        try
        {
            if (File.Exists(partialPath))
            {
                existingBytes = new FileInfo(partialPath).Length;
            }
        }
        catch
        {
            existingBytes = 0;
        }
        if (request.TotalBytes > 0 && existingBytes > request.TotalBytes)
        {
            DeleteFileQuiet(partialPath);
            existingBytes = 0;
        }
        if (request.TotalBytes > 0 && existingBytes == request.TotalBytes && existingBytes > 0)
        {
            request.Progress?.Invoke(existingBytes, request.TotalBytes);
            return;
        }

        using HttpClient client = CreateHttpClient(request.Proxy, TimeSpan.FromMinutes(180));
        using HttpRequestMessage httpRequest = new HttpRequestMessage(HttpMethod.Get, url);
        if (existingBytes > 0)
        {
            httpRequest.Headers.Range = new RangeHeaderValue(existingBytes, null);
        }
        using HttpResponseMessage response = await client.SendAsync(
            httpRequest, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
        if (existingBytes > 0 && response.StatusCode == HttpStatusCode.RequestedRangeNotSatisfiable)
        {
            if (request.TotalBytes > 0 && existingBytes >= request.TotalBytes)
            {
                request.Progress?.Invoke(request.TotalBytes, request.TotalBytes);
                return;
            }
            DeleteFileQuiet(partialPath);
            throw new IOException("服务器拒绝了续传范围。");
        }
        response.EnsureSuccessStatusCode();

        bool append = existingBytes > 0 &&
                      response.StatusCode == HttpStatusCode.PartialContent &&
                      File.Exists(partialPath);
        if (!append)
        {
            existingBytes = 0;
        }
        if (request.TotalBytes <= 0)
        {
            if (response.Content.Headers.ContentRange?.Length is long totalLength && totalLength > 0)
            {
                request.TotalBytes = totalLength;
            }
            else if (response.Content.Headers.ContentLength is long responseLength && responseLength > 0)
            {
                request.TotalBytes = existingBytes + responseLength;
            }
        }

        request.Progress?.Invoke(existingBytes, request.TotalBytes > 0 ? request.TotalBytes : existingBytes);
        using Stream stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        using FileStream fileStream = new FileStream(
            partialPath,
            append ? FileMode.Append : FileMode.Create,
            FileAccess.Write,
            FileShare.None,
            SegmentBufferBytes,
            FileOptions.Asynchronous | FileOptions.SequentialScan);
        byte[] buffer = new byte[SegmentBufferBytes];
        long downloadedBytes = existingBytes;
        DateTime lastReport = DateTime.MinValue;
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            int read = await stream.ReadAsync(buffer.AsMemory(0, buffer.Length), cancellationToken).ConfigureAwait(false);
            if (read <= 0)
            {
                break;
            }
            await fileStream.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
            downloadedBytes += read;
            DateTime now = DateTime.UtcNow;
            if ((now - lastReport).TotalMilliseconds >= 200)
            {
                lastReport = now;
                request.Progress?.Invoke(downloadedBytes, request.TotalBytes > 0 ? request.TotalBytes : downloadedBytes);
            }
        }
        await fileStream.FlushAsync(cancellationToken).ConfigureAwait(false);
        request.Progress?.Invoke(downloadedBytes, request.TotalBytes > 0 ? request.TotalBytes : downloadedBytes);
    }

    private static async Task<List<DownloadCandidate>> ProbeCandidatesAsync(
        List<string> urls,
        long expectedTotal,
        string proxy,
        CancellationToken cancellationToken)
    {
        using CancellationTokenSource probeCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        probeCts.CancelAfter(TimeSpan.FromSeconds(8));
        List<Task<DownloadCandidate?>> pending = new List<Task<DownloadCandidate?>>();
        foreach (string url in urls)
        {
            pending.Add(ProbeCandidateAsync(url, expectedTotal, proxy, probeCts.Token));
        }

        List<DownloadCandidate> results = new List<DownloadCandidate>();
        DateTime started = DateTime.UtcNow;
        DateTime deadline = started.AddSeconds(8);
        DateTime? graceDeadline = null;
        while (pending.Count > 0)
        {
            cancellationToken.ThrowIfCancellationRequested();
            DateTime now = DateTime.UtcNow;
            DateTime stopAt = graceDeadline.HasValue && graceDeadline.Value < deadline ? graceDeadline.Value : deadline;
            TimeSpan remaining = stopAt - now;
            if (remaining <= TimeSpan.Zero)
            {
                break;
            }
            Task timeoutTask = Task.Delay(remaining, CancellationToken.None);
            Task completed = await Task.WhenAny(pending.Cast<Task>().Append(timeoutTask)).ConfigureAwait(false);
            if (completed == timeoutTask)
            {
                break;
            }
            if (completed is Task<DownloadCandidate?> probeTask)
            {
                pending.Remove(probeTask);
                DownloadCandidate? candidate = null;
                try
                {
                    candidate = await probeTask.ConfigureAwait(false);
                }
                catch
                {
                    candidate = null;
                }
                if (candidate != null)
                {
                    results.Add(candidate);
                    if (!graceDeadline.HasValue)
                    {
                        graceDeadline = DateTime.UtcNow.AddMilliseconds(800);
                    }
                }
            }
        }

        probeCts.Cancel();
        try
        {
            await Task.WhenAll(pending.Cast<Task>()).ConfigureAwait(false);
        }
        catch
        {
        }
        cancellationToken.ThrowIfCancellationRequested();
        List<DownloadCandidate> ordered = results
            .OrderByDescending(c => c.SupportsRange)
            .ThenByDescending(c => c.BytesPerSecond)
            .ToList();
        if (ordered.Count > 0 && urls.Count > 0 && expectedTotal > 0 &&
            !ordered.Any(c => string.Equals(c.Url, urls[0], StringComparison.OrdinalIgnoreCase)))
        {
            // 测速时官方节点可能因为首包慢被提前取消，仍把它保留为最后的稳定回退。
            ordered.Add(new DownloadCandidate
            {
                Url = urls[0],
                SupportsRange = true,
                TotalBytes = expectedTotal,
                BytesPerSecond = 0
            });
        }
        return ordered;
    }

    private static async Task<DownloadCandidate?> ProbeCandidateAsync(
        string url,
        long expectedTotal,
        string proxy,
        CancellationToken cancellationToken)
    {
        try
        {
            using HttpClient client = CreateHttpClient(proxy, TimeSpan.FromSeconds(10));
            using HttpRequestMessage request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.Range = new RangeHeaderValue(0, ProbeSampleBytes - 1);
            using HttpResponseMessage response = await client.SendAsync(
                request, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
            bool supportsRange = response.StatusCode == HttpStatusCode.PartialContent;
            if (!supportsRange && response.StatusCode != HttpStatusCode.OK)
            {
                return null;
            }

            long total = expectedTotal;
            if (supportsRange)
            {
                long? rangeTotal = response.Content.Headers.ContentRange?.Length;
                if (rangeTotal.HasValue && rangeTotal.Value > 0)
                {
                    if (expectedTotal > 0 && rangeTotal.Value != expectedTotal)
                    {
                        return null;
                    }
                    total = rangeTotal.Value;
                }
                else if (expectedTotal <= 0)
                {
                    return null;
                }
            }
            else
            {
                long? contentLength = response.Content.Headers.ContentLength;
                if (expectedTotal > 0 && contentLength.HasValue && contentLength.Value != expectedTotal)
                {
                    return null;
                }
                if (total <= 0 && contentLength.HasValue)
                {
                    total = contentLength.Value;
                }
            }

            Stopwatch stopwatch = Stopwatch.StartNew();
            using Stream stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            byte[] buffer = new byte[64 * 1024];
            long readTotal = 0;
            while (readTotal < ProbeSampleBytes)
            {
                int want = (int)Math.Min(buffer.Length, ProbeSampleBytes - readTotal);
                int read = await stream.ReadAsync(buffer.AsMemory(0, want), cancellationToken).ConfigureAwait(false);
                if (read <= 0)
                {
                    break;
                }
                readTotal += read;
            }
            stopwatch.Stop();
            if (readTotal <= 0)
            {
                return null;
            }
            double seconds = Math.Max(stopwatch.Elapsed.TotalSeconds, 0.001);
            return new DownloadCandidate
            {
                Url = url,
                SupportsRange = supportsRange,
                TotalBytes = total,
                BytesPerSecond = readTotal / seconds
            };
        }
        catch
        {
            return null;
        }
    }

    private static void EnsurePartialFileLength(string path, long totalBytes)
    {
        using FileStream fileStream = new FileStream(path, FileMode.OpenOrCreate, FileAccess.Write, FileShare.Read);
        if (fileStream.Length != totalBytes)
        {
            fileStream.SetLength(totalBytes);
        }
    }

    private static void DeleteFileQuiet(string path)
    {
        try
        {
            if (!string.IsNullOrEmpty(path) && File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch
        {
        }
    }
}