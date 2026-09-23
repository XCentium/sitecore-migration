using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Nevnet.Sitecore.Migration.Sdk;
using Nevnet.Sitecore.Migration.Sdk.Source;

namespace Nevnet.Sitecore.Migration.TestSupport
{
    public sealed class FakeRemoteProviderOptions
    {
        public int MaxConcurrentRequests { get; set; } = 4;
        public TimeSpan RequestTimeout { get; set; } = TimeSpan.FromSeconds(30);
        public TimeSpan RequestLatency { get; set; } = TimeSpan.Zero;
        public int MaxRetries { get; set; } = 2;
        public int TransientFailuresPerLocator { get; set; }
    }

    public sealed class FakeRemoteRepositoryProvider : IRepositoryProvider
    {
        private readonly IReadOnlyList<ProviderIndexRecord> records;
        private readonly IReadOnlyDictionary<string, IItemFields> fields;
        private readonly FakeRemoteProviderOptions options;
        private long upstreamEnumerationCount;

        public FakeRemoteRepositoryProvider(
            IReadOnlyList<ProviderIndexRecord> records,
            IReadOnlyDictionary<string, IItemFields> fields,
            FakeRemoteProviderOptions options = null)
        {
            this.records = records ?? throw new ArgumentNullException(nameof(records));
            this.fields = fields ?? throw new ArgumentNullException(nameof(fields));
            this.options = options ?? new FakeRemoteProviderOptions();
            if (this.options.MaxConcurrentRequests <= 0)
                throw new ArgumentOutOfRangeException(nameof(options), "MaxConcurrentRequests must be positive.");
            if (this.options.RequestTimeout <= TimeSpan.Zero)
                throw new ArgumentOutOfRangeException(nameof(options), "RequestTimeout must be positive.");
            if (this.options.MaxRetries < 0 || this.options.TransientFailuresPerLocator < 0)
                throw new ArgumentOutOfRangeException(nameof(options), "Retry values cannot be negative.");
        }

        public string Name => "fake-remote";
        public FakeRemoteOpenSource LastSource { get; private set; }
        public long UpstreamEnumerationCount => Interlocked.Read(ref upstreamEnumerationCount);

        public Task<IOpenRepositorySource> OpenAsync(
            RepositoryOpenRequest request,
            CancellationToken cancellationToken = default)
        {
            if (request == null)
                throw new ArgumentNullException(nameof(request));
            cancellationToken.ThrowIfCancellationRequested();

            var indexRecords = request.PersistedIndex?.Records;
            if (indexRecords == null)
            {
                Interlocked.Increment(ref upstreamEnumerationCount);
                indexRecords = records;
            }

            LastSource = new FakeRemoteOpenSource(
                request.Source ?? "fake-remote",
                indexRecords,
                fields,
                options,
                () => UpstreamEnumerationCount);
            return Task.FromResult<IOpenRepositorySource>(LastSource);
        }
    }

    public sealed class FakeRemoteOpenSource : IOpenRepositorySource, IProviderDiagnostics
    {
        private readonly IReadOnlyDictionary<string, IItemFields> fields;
        private readonly FakeRemoteProviderOptions options;
        private readonly SemaphoreSlim requestGate;
        private readonly ConcurrentDictionary<string, int> remainingFailures;
        private readonly Func<long> enumerationCount;
        private long requestCount;
        private long retryCount;
        private long throttleCount;
        private long timeoutCount;
        private long cancellationCount;
        private int activeRequests;
        private int peakConcurrentRequests;
        private int disposed;

        internal FakeRemoteOpenSource(
            string corpusIdentity,
            IReadOnlyList<ProviderIndexRecord> records,
            IReadOnlyDictionary<string, IItemFields> fields,
            FakeRemoteProviderOptions options,
            Func<long> enumerationCount)
        {
            Identity = new RepositoryIdentity("fake-remote", corpusIdentity, "1");
            IndexRecords = records.ToArray();
            this.fields = fields;
            this.options = options;
            this.enumerationCount = enumerationCount;
            requestGate = new SemaphoreSlim(options.MaxConcurrentRequests, options.MaxConcurrentRequests);
            remainingFailures = new ConcurrentDictionary<string, int>(StringComparer.Ordinal);
        }

        public RepositoryIdentity Identity { get; }
        public RepositoryCapabilities Capabilities { get; } = RepositoryCapabilities.Default;
        public IReadOnlyList<ProviderIndexRecord> IndexRecords { get; }

        public async ValueTask<IItemFields> LoadFieldsAsync(
            ProviderItemLocator locator,
            CancellationToken cancellationToken = default)
        {
            return await ExecuteAsync(locator, () =>
            {
                if (!fields.TryGetValue(locator.Value, out var value))
                    throw new RepositoryFormatException($"Fake remote item '{locator.Value}' was not found.");
                return value;
            }, cancellationToken).ConfigureAwait(false);
        }

        public async ValueTask<string> LoadBlobValueAsync(
            ProviderItemLocator locator,
            string language = null,
            int? version = null,
            CancellationToken cancellationToken = default)
        {
            return await ExecuteAsync(locator, () => $"blob:{locator.Value}:{language}:{version}", cancellationToken)
                .ConfigureAwait(false);
        }

        public ProviderDiagnosticsSnapshot GetProviderDiagnostics()
        {
            return new ProviderDiagnosticsSnapshot(
                requestCount: Interlocked.Read(ref requestCount),
                retryCount: Interlocked.Read(ref retryCount),
                throttleCount: Interlocked.Read(ref throttleCount),
                timeoutCount: Interlocked.Read(ref timeoutCount),
                cancellationCount: Interlocked.Read(ref cancellationCount),
                upstreamEnumerationCount: enumerationCount(),
                activeRequests: Volatile.Read(ref activeRequests),
                peakConcurrentRequests: Volatile.Read(ref peakConcurrentRequests));
        }

        public ValueTask DisposeAsync()
        {
            if (Interlocked.Exchange(ref disposed, 1) == 0)
                requestGate.Dispose();
            return default;
        }

        private async Task<T> ExecuteAsync<T>(
            ProviderItemLocator locator,
            Func<T> result,
            CancellationToken cancellationToken)
        {
            if (locator == null)
                throw new ArgumentNullException(nameof(locator));
            if (Volatile.Read(ref disposed) != 0)
                throw new ObjectDisposedException(nameof(FakeRemoteOpenSource));

            if (requestGate.CurrentCount == 0)
                Interlocked.Increment(ref throttleCount);
            try
            {
                await requestGate.WaitAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                Interlocked.Increment(ref cancellationCount);
                throw;
            }

            var active = Interlocked.Increment(ref activeRequests);
            UpdatePeak(active);
            try
            {
                for (var attempt = 0; ; attempt++)
                {
                    Interlocked.Increment(ref requestCount);
                    using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
                    {
                        timeout.CancelAfter(options.RequestTimeout);
                        try
                        {
                            if (options.RequestLatency > TimeSpan.Zero)
                                await Task.Delay(options.RequestLatency, timeout.Token).ConfigureAwait(false);
                            ThrowTransientFailure(locator);
                            return result();
                        }
                        catch (FakeRemoteTransientException) when (attempt < options.MaxRetries)
                        {
                            Interlocked.Increment(ref retryCount);
                        }
                        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
                        {
                            Interlocked.Increment(ref timeoutCount);
                            throw new TimeoutException($"Fake remote request for '{locator.Value}' timed out.");
                        }
                        catch (OperationCanceledException)
                        {
                            Interlocked.Increment(ref cancellationCount);
                            throw;
                        }
                    }
                }
            }
            finally
            {
                Interlocked.Decrement(ref activeRequests);
                requestGate.Release();
            }
        }

        private void ThrowTransientFailure(ProviderItemLocator locator)
        {
            var remaining = remainingFailures.GetOrAdd(locator.Value, options.TransientFailuresPerLocator);
            while (remaining > 0)
            {
                if (remainingFailures.TryUpdate(locator.Value, remaining - 1, remaining))
                    throw new FakeRemoteTransientException();
                remaining = remainingFailures[locator.Value];
            }
        }

        private void UpdatePeak(int active)
        {
            var peak = Volatile.Read(ref peakConcurrentRequests);
            while (active > peak)
            {
                var observed = Interlocked.CompareExchange(ref peakConcurrentRequests, active, peak);
                if (observed == peak)
                    return;
                peak = observed;
            }
        }

        private sealed class FakeRemoteTransientException : Exception
        {
        }
    }
}
