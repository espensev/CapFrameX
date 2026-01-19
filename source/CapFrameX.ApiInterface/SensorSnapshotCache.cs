using CapFrameX.Contracts.Sensor;
using System;
using System.Collections.Generic;
using System.Linq;

namespace CapFrameX.ApiInterface
{
    public class SensorSnapshotCache : IDisposable
    {
        private readonly IDisposable _subscription;
        private readonly object _lock = new object();
        private DateTime _timestampUtc;
        private IReadOnlyList<SensorReading> _readings;

        public SensorSnapshotCache(ISensorService sensorService)
        {
            _subscription = sensorService.SensorSnapshotStream.Subscribe(snapshot =>
            {
                var readings = snapshot.Item2
                    .Select(pair => new SensorReading
                    {
                        Name = pair.Key.Name,
                        SensorType = pair.Key.SensorType,
                        HardwareType = pair.Key.HardwareType,
                        Value = pair.Value
                    })
                    .ToList();

                lock (_lock)
                {
                    _timestampUtc = snapshot.Item1;
                    _readings = readings;
                }
            });
        }

        public bool TryGetSnapshot(out DateTime timestampUtc, out IReadOnlyList<SensorReading> readings)
        {
            lock (_lock)
            {
                timestampUtc = _timestampUtc;
                readings = _readings;
                return readings != null && readings.Count > 0;
            }
        }

        public void Dispose()
        {
            _subscription?.Dispose();
        }
    }

    public class SensorReading
    {
        public string Name { get; set; }

        public string SensorType { get; set; }

        public string HardwareType { get; set; }

        public float Value { get; set; }
    }
}
