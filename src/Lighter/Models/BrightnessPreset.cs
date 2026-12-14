using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace Lighter.Models;

public sealed class BrightnessPreset : INotifyPropertyChanged
{
    private string _name = string.Empty;
    private int _percent;
    private string _targetKey = string.Empty;
    private string _targetName = "All displays";

    public string Name
    {
        get => _name;
        set
        {
            if (_name == value)
            {
                return;
            }

            _name = value;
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

    public BrightnessPreset Clone() => new()
    {
        Name = Name,
        Percent = Percent,
        TargetKey = TargetKey,
        TargetName = TargetName
    };

    public static List<BrightnessPreset> CreateDefaults() => new()
    {
        new BrightnessPreset { Name = "Work", Percent = 80 },
        new BrightnessPreset { Name = "Evening", Percent = 50 },
        new BrightnessPreset { Name = "Night", Percent = 25 }
    };

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? name = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

