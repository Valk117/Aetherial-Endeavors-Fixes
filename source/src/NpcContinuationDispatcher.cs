using System;
using System.Threading;
using System.Threading.Tasks;

namespace AetherialEndeavorsFixes
{
    // Pure managed scheduling: Unity is only touched by callbacks on the captured
    // main-thread scheduler. Capture validity when scheduling, not after a delay.
    internal sealed class NpcContinuationDispatcher
    {
        readonly TaskScheduler scheduler;
        readonly int threadId;
        readonly Func<Func<bool>> captureLifetime;
        readonly Action<Exception> report;

        internal NpcContinuationDispatcher(TaskScheduler scheduler, Func<Func<bool>> captureLifetime, Action<Exception> report)
        {
            if (scheduler == null || captureLifetime == null) throw new ArgumentNullException();
            this.scheduler = scheduler;
            this.captureLifetime = captureLifetime;
            this.report = report;
            threadId = Thread.CurrentThread.ManagedThreadId;
        }

        void RequireMainThread()
        {
            if (Thread.CurrentThread.ManagedThreadId != threadId)
                throw new InvalidOperationException("NPC continuation must be scheduled and executed on the Unity main thread.");
        }

        internal Task<object> Continue(Task task, Func<Task, object> callback)
        {
            RequireMainThread();
            if (task == null || callback == null) throw new ArgumentNullException();
            Func<bool> alive = captureLifetime();
            return task.ContinueWith(antecedent =>
            {
                RequireMainThread();
                if (!alive()) return null;
                try { return callback(antecedent); }
                catch (Exception ex) { if (report != null) report(ex); throw; }
            }, CancellationToken.None, TaskContinuationOptions.None, scheduler);
        }

        internal Task Continue(Task task, Action<Task> callback)
        {
            if (callback == null) throw new ArgumentNullException();
            return Continue(task, antecedent => { callback(antecedent); return null; });
        }
    }
}
