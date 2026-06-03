#nullable enable
using System.Diagnostics;

namespace SierraSizingController;

internal sealed class DomRenderMetrics
{
    private const int Window = 60;
    private static readonly double TicksPerMs = Stopwatch.Frequency / 1000.0;

    private readonly double[] _paintMs = new double[Window];
    private readonly long[] _frameStart = new long[Window];
    private int _count;
    private int _head;

    public void RecordFrame(long startTimestamp, long elapsedTicks)
    {
        _paintMs[_head] = elapsedTicks / TicksPerMs;
        _frameStart[_head] = startTimestamp;
        _head = (_head + 1) % Window;
        if (_count < Window)
            ++_count;
    }

    public double AveragePaintMs
    {
        get
        {
            if (_count == 0)
                return 0.0;
            double sum = 0.0;
            for (int i = 0; i < _count; ++i)
                sum += _paintMs[i];
            return sum / _count;
        }
    }

    public double MaxPaintMs
    {
        get
        {
            double max = 0.0;
            for (int i = 0; i < _count; ++i)
                max = Math.Max(max, _paintMs[i]);
            return max;
        }
    }

    public int SlowFrameCount
    {
        get
        {
            int slow = 0;
            for (int i = 0; i < _count; ++i)
            {
                if (_paintMs[i] >= 33.0)
                    ++slow;
            }
            return slow;
        }
    }

    public double Fps
    {
        get
        {
            if (_count < 2)
                return 0.0;
            int newest = (_head - 1 + Window) % Window;
            int oldest = (_head - _count + Window) % Window;
            double spanMs =
                (_frameStart[newest] - _frameStart[oldest]) / TicksPerMs;
            if (spanMs <= 0.0)
                return 0.0;
            return (_count - 1) * 1000.0 / spanMs;
        }
    }

    public string Format()
    {
        return $"FPS {Fps:0} Paint {AveragePaintMs:0.0}/{MaxPaintMs:0.0}ms Slow {SlowFrameCount}";
    }
}
