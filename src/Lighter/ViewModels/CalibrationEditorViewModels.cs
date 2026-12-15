using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using Lighter.Models;

namespace Lighter.ViewModels;

public sealed class CalibrationTargetEditor : INotifyPropertyChanged
{
    private string _label;
    private string _kelvinText;
    private string _gammaText;
    private string _contrastText;
    private string _brightnessText;

    public CalibrationTargetEditor(string key, string label, CalibrationTarget? target)
    {
        Key = key;
        _label = label;
        var source = target ?? new CalibrationTarget();
        _kelvinText = source.Kelvin.ToString(CultureInfo.InvariantCulture);
        _gammaText = source.Gamma.ToString("0.###", CultureInfo.InvariantCulture);
        _contrastText = source.Contrast?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;
        _brightnessText = source.Brightness?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;
    }

    public string Key { get; }

    public string Label
    {
        get => _label;
        set
        {
            if (_label == value)
            {
                return;
            }

            _label = value;
            OnPropertyChanged();
        }
    }

    public string KelvinText
    {
        get => _kelvinText;
        set
        {
            if (_kelvinText == value)
            {
                return;
            }

            _kelvinText = value;
            OnPropertyChanged();
        }
    }

    public string GammaText
    {
        get => _gammaText;
        set
        {
            if (_gammaText == value)
            {
                return;
            }

            _gammaText = value;
            OnPropertyChanged();
        }
    }

    public string ContrastText
    {
        get => _contrastText;
        set
        {
            if (_contrastText == value)
            {
                return;
            }

            _contrastText = value;
            OnPropertyChanged();
        }
    }

    public string BrightnessText
    {
        get => _brightnessText;
        set
        {
            if (_brightnessText == value)
            {
                return;
            }

            _brightnessText = value;
            OnPropertyChanged();
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? name = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
