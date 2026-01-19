using EmbedIO;
using EmbedIO.Routing;
using EmbedIO.WebApi;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace CapFrameX.ApiInterface
{
    public class HardwareStatsController : WebApiController
    {
        private readonly SensorSnapshotCache _snapshotCache;

        public HardwareStatsController(SensorSnapshotCache snapshotCache)
        {
            _snapshotCache = snapshotCache;
        }

        [Route(HttpVerbs.Get, "/hardware")]
        public object GetHardwareStats([QueryField] bool includeSensors = false)
        {
            if (!_snapshotCache.TryGetSnapshot(out var timestampUtc, out var readings))
            {
                Response.StatusCode = 503;
                return new
                {
                    Message = "Sensor snapshot not ready"
                };
            }

            var summary = HardwareStatsSummaryBuilder.Build(readings);

            if (!includeSensors)
            {
                return new
                {
                    TimestampUtc = timestampUtc,
                    Summary = summary
                };
            }

            return new
            {
                TimestampUtc = timestampUtc,
                Summary = summary,
                Sensors = readings
            };
        }
    }

    internal static class HardwareStatsSummaryBuilder
    {
        private static readonly StringComparison Comparison = StringComparison.OrdinalIgnoreCase;

        public static HardwareStatsSummary Build(IReadOnlyList<SensorReading> readings)
        {
            var cpuReadings = readings.Where(r => string.Equals(r.HardwareType, "CPU", Comparison)).ToList();
            var memoryReadings = readings.Where(r => string.Equals(r.HardwareType, "Memory", Comparison)).ToList();
            var gpuReadings = readings.Where(r => IsGpu(r.HardwareType)).ToList();

            return new HardwareStatsSummary
            {
                Cpu = new CpuStats
                {
                    LoadPercent = GetSingle(cpuReadings, "Load", "CPU Total", "Total"),
                    TemperatureC = GetSingle(cpuReadings, "Temperature", "CPU Package", "CPU Die", "Tdie"),
                    PowerW = GetSingle(cpuReadings, "Power", "CPU Package", "Package"),
                    ClockMHz = GetAverage(cpuReadings, "Clock", "CPU Core")
                },
                Gpu = new GpuStats
                {
                    LoadPercent = GetSingle(gpuReadings, "Load", "GPU Core", "Core"),
                    TemperatureC = GetSingle(gpuReadings, "Temperature", "GPU Core", "Core"),
                    PowerW = GetSingle(gpuReadings, "Power", "GPU Package", "Package", "GPU"),
                    ClockMHz = GetSingle(gpuReadings, "Clock", "GPU Core", "Core"),
                    MemoryClockMHz = GetSingle(gpuReadings, "Clock", "GPU Memory", "Memory"),
                    MemoryUsedMB = GetSingle(gpuReadings, "Data", "Memory Used", "Memory")
                },
                Memory = new MemoryStats
                {
                    LoadPercent = GetSingle(memoryReadings, "Load", "Memory"),
                    Used = GetSingle(memoryReadings, "Data", "Memory Used", "Used"),
                    Available = GetSingle(memoryReadings, "Data", "Memory Available", "Available"),
                    Total = GetSingle(memoryReadings, "Data", "Memory Total", "Total")
                },
                Fps = new FpsStats
                {
                    Current = null,
                    Source = "Unavailable (no FPS provider configured)"
                }
            };
        }

        private static bool IsGpu(string hardwareType)
        {
            if (string.IsNullOrWhiteSpace(hardwareType))
            {
                return false;
            }

            return hardwareType.Equals("GpuAmd", Comparison)
                || hardwareType.Equals("GpuNvidia", Comparison)
                || hardwareType.Equals("GpuIntel", Comparison);
        }

        private static double? GetSingle(List<SensorReading> readings, string sensorType, params string[] nameContains)
        {
            if (readings == null || readings.Count == 0)
            {
                return null;
            }

            var filtered = readings
                .Where(r => string.Equals(r.SensorType, sensorType, Comparison))
                .ToList();

            if (filtered.Count == 0)
            {
                return null;
            }

            foreach (var pattern in nameContains)
            {
                var match = filtered.FirstOrDefault(r => r.Name != null && r.Name.IndexOf(pattern, Comparison) >= 0);
                if (match != null)
                {
                    return ToNullableDouble(match.Value);
                }
            }

            return ToNullableDouble(filtered[0].Value);
        }

        private static double? GetAverage(List<SensorReading> readings, string sensorType, params string[] nameContains)
        {
            if (readings == null || readings.Count == 0)
            {
                return null;
            }

            var filtered = readings
                .Where(r => string.Equals(r.SensorType, sensorType, Comparison))
                .ToList();

            if (filtered.Count == 0)
            {
                return null;
            }

            if (nameContains != null && nameContains.Length > 0)
            {
                filtered = filtered
                    .Where(r => nameContains.Any(pattern => r.Name != null && r.Name.IndexOf(pattern, Comparison) >= 0))
                    .ToList();
            }

            if (filtered.Count == 0)
            {
                return null;
            }

            return ToNullableDouble(filtered.Average(r => r.Value));
        }

        private static double? ToNullableDouble(float value)
        {
            if (float.IsNaN(value) || float.IsInfinity(value))
            {
                return null;
            }

            return Convert.ToDouble(value, CultureInfo.InvariantCulture);
        }
    }

    public class HardwareStatsSummary
    {
        public CpuStats Cpu { get; set; }

        public GpuStats Gpu { get; set; }

        public MemoryStats Memory { get; set; }

        public FpsStats Fps { get; set; }
    }

    public class CpuStats
    {
        public double? LoadPercent { get; set; }

        public double? TemperatureC { get; set; }

        public double? PowerW { get; set; }

        public double? ClockMHz { get; set; }
    }

    public class GpuStats
    {
        public double? LoadPercent { get; set; }

        public double? TemperatureC { get; set; }

        public double? PowerW { get; set; }

        public double? ClockMHz { get; set; }

        public double? MemoryClockMHz { get; set; }

        public double? MemoryUsedMB { get; set; }
    }

    public class MemoryStats
    {
        public double? LoadPercent { get; set; }

        public double? Used { get; set; }

        public double? Available { get; set; }

        public double? Total { get; set; }
    }

    public class FpsStats
    {
        public double? Current { get; set; }

        public string Source { get; set; }
    }
}
