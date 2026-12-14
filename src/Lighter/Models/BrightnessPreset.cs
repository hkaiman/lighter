using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace Lighter.Models;

public sealed class BrightnessPreset : INotifyPropertyChanged
{
    private string _name = string.Empty;
    private int _percent;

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

    public BrightnessPreset Clone() => new() { Name = Name, Percent = Percent };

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
