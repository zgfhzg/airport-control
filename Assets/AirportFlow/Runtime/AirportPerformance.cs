using System;
using System.Threading.Tasks;

namespace AirportFlow
{
    public sealed class FixedSimulationClock
    {
        private const double TickSeconds = .05;
        private const int MaxTicksPerFrame = 8;
        private double pending;
        private int remaining;

        public void BeginFrame(double elapsed, int speed)
        {
            pending = Math.Min(.75, pending + Math.Min(.25, Math.Max(0, elapsed)) * speed);
            remaining = MaxTicksPerFrame;
        }

        public bool TryConsumeTick()
        {
            if (remaining == 0 || pending + 1e-9 < TickSeconds) return false;
            remaining--;
            pending = Math.Max(0, pending - TickSeconds);
            return true;
        }

        public void Reset()
        {
            pending = 0;
            remaining = 0;
        }
    }

    public sealed class ThermalFrameBudget
    {
        private float lastHot = float.NegativeInfinity;
        public int Observe(bool prefer30, int thermalState, float now)
        {
            // NSProcessInfoThermalStateSerious and Critical. Cool down before raising the cap again.
            if (thermalState >= 2) lastHot = now;
            return prefer30 || now - lastHot < 25 ? 30 : 60;
        }
    }

    internal sealed class RouteFrontier
    {
        private readonly int[] heap, positions, arrivalOrder;
        private readonly float[] priorities;
        private int count, serial;

        internal RouteFrontier(int capacity)
        {
            heap = new int[capacity + 1];
            positions = new int[capacity];
            arrivalOrder = new int[capacity];
            priorities = new float[capacity];
        }

        internal void Reset()
        {
            Array.Clear(positions, 0, positions.Length);
            count = serial = 0;
        }

        private bool Before(int a, int b) => priorities[a] < priorities[b] ||
            (priorities[a] == priorities[b] && arrivalOrder[a] < arrivalOrder[b]);

        internal void Offer(int node, float cost)
        {
            int index = positions[node];
            if (index == 0)
            {
                index = ++count;
                arrivalOrder[node] = serial++;
            }
            priorities[node] = cost;
            while (index > 1 && Before(node, heap[index / 2]))
            {
                heap[index] = heap[index / 2];
                positions[heap[index]] = index;
                index /= 2;
            }
            heap[index] = node;
            positions[node] = index;
        }

        internal bool Pop(out int node)
        {
            node = 0;
            if (count == 0) return false;
            node = heap[1];
            positions[node] = 0;
            int last = heap[count--];
            if (count == 0) return true;
            int index = 1;
            while (index * 2 <= count)
            {
                int child = index * 2;
                if (child < count && Before(heap[child + 1], heap[child])) child++;
                if (!Before(heap[child], last)) break;
                heap[index] = heap[child];
                positions[heap[index]] = index;
                index = child;
            }
            heap[index] = last;
            positions[last] = index;
            return true;
        }
    }

    public sealed class CheckpointWriter
    {
        private readonly object mutex = new object();
        private readonly SessionJournal journal;
        private Task worker;
        private string pending, requested, committed;
        private bool failed;

        public CheckpointWriter(SessionJournal journal, string loaded)
        {
            this.journal = journal;
            requested = committed = loaded;
        }

        public bool Failed { get { lock (mutex) return failed; } }

        public void Schedule(string snapshot)
        {
            lock (mutex)
            {
                if (!failed && requested == snapshot) return;
                requested = pending = snapshot;
                if (worker == null) worker = Task.Run(Drain);
            }
        }

        private void Drain()
        {
            while (true)
            {
                string snapshot;
                lock (mutex)
                {
                    snapshot = pending;
                    pending = null;
                    if (snapshot == null) { worker = null; return; }
                    if (snapshot == committed) { failed = false; continue; }
                }
                bool written = journal.Store(snapshot);
                lock (mutex)
                {
                    failed = !written;
                    if (written) committed = snapshot;
                }
            }
        }

        public bool Flush(int milliseconds)
        {
            Task work;
            lock (mutex) work = worker;
            return (work == null || work.Wait(milliseconds)) && !Failed;
        }
    }
}
