using Windows.Devices.Sensors;

namespace Lighter.Services;

public sealed class AmbientLightService : IDisposable
{
    private LightSensor? _sensor;
    private bool _started;
    private bool _disposed;

    public bool IsAvailable => _sensor is not null;

    public double? LastLux { get; private set; }

    public event EventHandler<double>? LuxChanged;

    public bool Start()
    {
        if (_started)
        {
            return IsAvailable;
        }

        _started = true;

        try
        {
            _sensor = LightSensor.GetDefault();
            if (_sensor is null)
            {
                return false;
            }

            _sensor.ReportInterval = 1000;
            _sensor.ReadingChanged += OnReadingChanged;
            return true;
        }
        catch
        {
            _sensor = null;
            return false;
        }
    }

    public void Stop()
    {
        if (_sensor is not null)
        {
            try
            {
                _sensor.ReadingChanged -= OnReadingChanged;
            }
            catch
            {
                // sensor teardown is best-effort
            }
        }

        _sensor = null;
        _started = false;
    }

    private void OnReadingChanged(LightSensor sender, LightSensorReadingChangedEventArgs args)
    {
        try
        {
            var lux = args.Reading.IlluminanceInLux;
            LastLux = lux;
            LuxChanged?.Invoke(this, lux);
        }
        catch
        {
            // sensor readings are best-effort
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        Stop();
        LuxChanged = null;
    }
}
