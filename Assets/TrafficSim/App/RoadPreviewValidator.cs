using System;
using System.Threading;
using System.Threading.Tasks;
using TrafficSim.Network;

namespace TrafficSim.App
{
    public enum RoadPreviewState { None, Pending, Valid, Invalid }
    /// <summary>One worker, latest request only. All returned data is consumed by the main-thread controller.</summary>
    public sealed class RoadPreviewValidator : IDisposable
    {
        private Task<RoadBuildProposal> worker;
        private CancellationTokenSource cancellation;
        private Func<CancellationToken, RoadBuildProposal> pending;
        private MapDocument source, workerSource;
        private long workerGeneration;
        private double due;
        public long Generation { get; private set; }
        public RoadPreviewState State { get; private set; }
        public RoadBuildProposal Result { get; private set; }
        public Exception Failure { get; private set; }
        public long ResultGeneration { get; private set; } = -1;
        public void Request(MapDocument document, Func<CancellationToken, RoadBuildProposal> evaluate, double now, bool immediate = false)
        {
            cancellation?.Cancel(); Generation++; source = document; pending = immediate ? null : evaluate; due = now;
            Result = null; Failure = null; State = RoadPreviewState.Pending;
            if (immediate)
            {
                try { Result = evaluate(CancellationToken.None); State = Result.Valid ? RoadPreviewState.Valid : RoadPreviewState.Invalid; }
                catch (Exception e) { Failure = e; State = RoadPreviewState.Invalid; }
                ResultGeneration = Generation;
            }
        }
        public void Expedite(double now) => due = now;
        public void Tick(double now, MapDocument current)
        {
            if (source != null && !ReferenceEquals(source, current)) Cancel();
            if (worker != null && worker.IsCompleted)
            {
                try
                {
                    var result = worker.GetAwaiter().GetResult();
                    if (workerGeneration == Generation && ReferenceEquals(workerSource, current))
                    { Result = result; ResultGeneration = Generation; State = result.Valid ? RoadPreviewState.Valid : RoadPreviewState.Invalid; }
                }
                catch (OperationCanceledException) { }
                catch (Exception e)
                { if (workerGeneration == Generation) { Failure = e; ResultGeneration = Generation; State = RoadPreviewState.Invalid; } }
                finally { worker = null; cancellation.Dispose(); cancellation = null; }
            }
            if (worker == null && pending != null && now >= due)
            {
                var evaluate = pending; pending = null; cancellation = new CancellationTokenSource(); var token = cancellation.Token;
                workerGeneration = Generation; workerSource = source;
                worker = Task.Run(() => evaluate(token), token);
            }
        }
        public bool CanCommit(MapDocument current) => State == RoadPreviewState.Valid && ResultGeneration == Generation && ReferenceEquals(Result.Source, current);
        public void Cancel()
        { Generation++; cancellation?.Cancel(); pending = null; source = null; Result = null; Failure = null; State = RoadPreviewState.None; }
        public void Dispose()
        {
            Cancel();
            if (worker == null) return;
            var task = worker; var ownedCancellation = cancellation; worker = null; cancellation = null;
            _ = task.ContinueWith(t => { _ = t.Exception; ownedCancellation?.Dispose(); }, TaskScheduler.Default);
        }
    }
}
