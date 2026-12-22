using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading;
using Straylight.Engine.Managers.Threads;
using Jolt = JoltPhysicsSharp;

namespace Straylight.Framework.Gameplay.Physics;

/// <summary>
/// Where Jolt's jobs run, so Jolt starts no thread of its own. Inline, each job runs on the stepping thread the moment Jolt hands it
/// over, as Jolt's single-threaded job system does. Shared, the step is one range of a Thread Manager call and the workers' ranges
/// take the jobs Jolt queues until the step is done; a job Jolt waits for and nobody took, it runs itself.
/// </summary>
internal sealed unsafe partial class PhysicsJobs : IDisposable
{
    private const int MaxBarriers = 8;

    private readonly ThreadManager _threads;
    private readonly CallbackJobSystem _inline;
    private readonly CallbackJobSystem? _shared;
    private readonly Lock _lock = new Lock();
    private GCHandle _self;
    private nint[] _functions;
    private nint[] _arguments;
    private int _head;
    private int _count;
    private volatile int _done;

    public PhysicsJobs(ThreadManager threads)
    {
        _threads = threads;
        _functions = new nint[4096];
        _arguments = new nint[4096];
        _self = GCHandle.Alloc(this);
        JobSystemConfig inline = new JobSystemConfig();
        inline.QueueJob = &RunNow;
        inline.QueueJobs = &RunAllNow;
        inline.MaxConcurrency = 1;
        inline.MaxBarriers = MaxBarriers;
        _inline = new CallbackJobSystem(JPH_JobSystemCallback_Create(&inline));
        if (threads.WorkerCount > 0)
        {
            JobSystemConfig shared = new JobSystemConfig();
            shared.Context = GCHandle.ToIntPtr(_self);
            shared.QueueJob = &Queue;
            shared.QueueJobs = &QueueAll;
            shared.MaxConcurrency = (uint)(threads.WorkerCount + 1);
            shared.MaxBarriers = MaxBarriers;
            _shared = new CallbackJobSystem(JPH_JobSystemCallback_Create(&shared));
        }
    }

    /// <summary>Whether there are workers to share a step with.</summary>
    public bool CanShare
    {
        get
        {
            return _shared is not null;
        }
    }

    public Jolt.PhysicsUpdateError Update(Jolt.PhysicsSystem system, float seconds, bool shared)
    {
        if (!shared || _shared is null)
        {
            return system.Update(seconds, 1, _inline);
        }

        _done = 0;
        StepJob job = new StepJob();
        job.Jobs = this;
        job.System = system;
        job.JobSystem = _shared;
        job.Seconds = seconds;
        _threads.For(ref job, _threads.WorkerCount + 1, 1);
        return job.Error;
    }

    public void Dispose()
    {
        _shared?.Dispose();
        _inline.Dispose();
        if (_self.IsAllocated)
        {
            _self.Free();
        }
    }

    [LibraryImport("joltc")]
    [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
    private static partial nint JPH_JobSystemCallback_Create(JobSystemConfig* config);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void Run(nint function, nint argument)
    {
        ((delegate* unmanaged[Cdecl]<nint, void>)function)(argument);
    }

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
    private static void RunNow(nint context, nint function, nint argument)
    {
        Run(function, argument);
    }

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
    private static void RunAllNow(nint context, nint function, nint* arguments, uint count)
    {
        for (uint i = 0; i < count; i++)
        {
            Run(function, arguments[i]);
        }
    }

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
    private static void Queue(nint context, nint function, nint argument)
    {
        PhysicsJobs jobs = (PhysicsJobs)GCHandle.FromIntPtr(context).Target!;
        jobs.Add(function, argument);
    }

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
    private static void QueueAll(nint context, nint function, nint* arguments, uint count)
    {
        PhysicsJobs jobs = (PhysicsJobs)GCHandle.FromIntPtr(context).Target!;
        for (uint i = 0; i < count; i++)
        {
            jobs.Add(function, arguments[i]);
        }
    }

    private void Add(nint function, nint argument)
    {
        lock (_lock)
        {
            if (_count == _functions.Length)
            {
                Grow();
            }

            int at = (_head + _count) & (_functions.Length - 1);
            _functions[at] = function;
            _arguments[at] = argument;
            _count++;
        }
    }

    private bool TryTake(out nint function, out nint argument)
    {
        lock (_lock)
        {
            if (_count == 0)
            {
                function = 0;
                argument = 0;
                return false;
            }

            function = _functions[_head];
            argument = _arguments[_head];
            _head = (_head + 1) & (_functions.Length - 1);
            _count--;
            return true;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void Grow()
    {
        int size = _functions.Length * 2;
        nint[] functions = new nint[size];
        nint[] arguments = new nint[size];
        for (int i = 0; i < _count; i++)
        {
            int at = (_head + i) & (_functions.Length - 1);
            functions[i] = _functions[at];
            arguments[i] = _arguments[at];
        }

        _functions = functions;
        _arguments = arguments;
        _head = 0;
    }

    // Runs queued jobs until the step is done, then whatever is left: a job Jolt already ran itself only lets go of its handle.
    private void Pump()
    {
        SpinWait spin = new SpinWait();
        while (_done == 0)
        {
            nint function;
            nint argument;
            if (TryTake(out function, out argument))
            {
                Run(function, argument);
                spin = new SpinWait();
            }
            else
            {
                spin.SpinOnce(-1);
            }
        }

        Drain();
    }

    private void Drain()
    {
        nint function;
        nint argument;
        while (TryTake(out function, out argument))
        {
            Run(function, argument);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct JobSystemConfig
    {
        public nint Context;
        public delegate* unmanaged[Cdecl]<nint, nint, nint, void> QueueJob;
        public delegate* unmanaged[Cdecl]<nint, nint, nint*, uint, void> QueueJobs;
        public uint MaxConcurrency;
        public uint MaxBarriers;
    }

    // Range 0 steps the world, the other ranges take jobs.
    private struct StepJob : IRangeJob
    {
        public PhysicsJobs Jobs;
        public Jolt.PhysicsSystem System;
        public Jolt.JobSystem JobSystem;
        public float Seconds;
        public Jolt.PhysicsUpdateError Error;

        public void Execute(int start, int end)
        {
            for (int index = start; index < end; index++)
            {
                if (index == 0)
                {
                    Error = System.Update(Seconds, 1, JobSystem);
                    Jobs._done = 1;
                    Jobs.Drain();
                }
                else
                {
                    Jobs.Pump();
                }
            }
        }
    }

    // Jolt's own job system type over a handle the C API made, so the binding's step takes it and disposes it.
    private sealed class CallbackJobSystem : Jolt.JobSystem
    {
        public CallbackJobSystem(nint handle)
            : base(handle, true)
        {
        }
    }
}
