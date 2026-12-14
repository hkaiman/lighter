using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace Lighter.Models;

public sealed class BrightnessSchedule : INotifyPropertyChanged
{
    private bool _enabled = true;
    private string _start = "22:00";
    private string _end = "07:00";
    private int _percent = 25;
    private bool _solar;
    private string _targetKey = string.Empty;
    private string _targetName = "All displays";

    public bool Enabled
    {
        get => _enabled;
        set
        {
            if (_enabled == value)
            {
                return;
            }

            _enabled = value;
            OnPropertyChanged();
        }
    }

    public string Start
    {
        get => _start;
        set
        {
            if (_start == value)
            {
                return;
            }

            _start = value;
            OnPropertyChanged();
        }
    }

    public string End
    {
        get => _end;
        set
        {
            if (_end == value)
            {
                return;
            }

            _end = value;
            OnPropertyChanged();
        }
    }

    public int Percent
    {
        get => _percent;
        set
        {
            var clamped = Math.Clamp(value, 0, 100);
            if (_percent == clamped)
            {
                return;
            }

            _percent = clamped;
            OnPropertyChanged();
        }
    }

    public bool Solar
    {
        get => _solar;
        set
        {
            if (_solar == value)
            {
                return;
            }

            _solar = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(FixedTimesEnabled));
        }
    }

    public bool FixedTimesEnabled => !_solar;

    public string TargetKey
    {
        get => _targetKey;
        set
        {
            if (_targetKey == value)
            {
                return;
            }

            _targetKey = value;
            OnPropertyChanged();
        }
    }

    public string TargetName
    {
        get => _targetName;
        set
        {
            if (_targetName == value)
            {
                return;
            }

            _targetName = value;
            OnPropertyChanged();
        }
    }

    public BrightnessSchedule Clone() => new()
    {
        Enabled = Enabled,
        Start = Start,
        End = End,
        Percent = Percent,
        Solar = Solar,
        TargetKey = TargetKey,
        TargetName = TargetName
    };

    public static BrightnessSchedule CreateDefault() => new();

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? name = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

