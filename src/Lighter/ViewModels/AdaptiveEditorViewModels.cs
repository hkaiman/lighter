using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using Lighter.Models;

namespace Lighter.ViewModels;

public sealed class ProfileEditorViewModel : INotifyPropertyChanged
{
    private string _name;

    public ProfileEditorViewModel(AdaptiveProfile profile, IEnumerable<(string Key, string Label)> availableTargets)
    {
        _name = profile.Name;
        Targets = new ObservableCollection<ProfileTargetEditor>();

        foreach (var pair in profile.Targets.OrderBy(pair => pair.Key == "*" ? string.Empty : pair.Key, StringComparer.OrdinalIgnoreCase))
        {
            Targets.Add(new ProfileTargetEditor(pair.Key, LabelFor(pair.Key, availableTargets), pair.Value));
        }

        EnsureTargets(availableTargets);
    }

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

    public ObservableCollection<ProfileTargetEditor> Targets { get; }

    public void EnsureTargets(IEnumerable<(string Key, string Label)> availableTargets)
    {
        foreach (var target in availableTargets)
        {
            if (Targets.Any(existing => string.Equals(existing.Key, target.Key, StringComparison.OrdinalIgnoreCase)))
            {
                foreach (var existing in Targets.Where(existing => string.Equals(existing.Key, target.Key, StringComparison.OrdinalIgnoreCase)))
                {
                    existing.Label = target.Label;
                }

                continue;
            }

            Targets.Add(new ProfileTargetEditor(target.Key, target.Label, new DisplayTarget()));
        }
    }

    private static string LabelFor(string key, IEnumerable<(string Key, string Label)> availableTargets)
    {
        if (key == "*")
        {
            return "All other displays";
        }

        return availableTargets.FirstOrDefault(target =>
            string.Equals(target.Key, key, StringComparison.OrdinalIgnoreCase)).Label ?? key;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? name = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

public sealed class ProfileTargetEditor : INotifyPropertyChanged
{
    private string _label;
    private string _brightnessText;
    private string _warmthText;
    private string _contrastText;
    private int _gammaMode;

    public ProfileTargetEditor(string key, string label, DisplayTarget? target)
    {
        Key = key;
        _label = label;
        _brightnessText = target?.Brightness?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;
        _warmthText = target?.Warmth?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;
        _contrastText = target?.Contrast?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;
        _gammaMode = target?.GammaDimming switch { true => 1, false => 2, _ => 0 };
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

    public string WarmthText
    {
        get => _warmthText;
        set
        {
            if (_warmthText == value)
            {
                return;
            }

            _warmthText = value;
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

    public int GammaMode
    {
        get => _gammaMode;
        set
        {
            if (_gammaMode == value)
            {
                return;
            }

            _gammaMode = value;
            OnPropertyChanged();
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? name = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

public sealed class RuleEditorViewModel : INotifyPropertyChanged
{
    private readonly AdaptiveRule _source;
    private string _processName;
    private string _profileName;
    private string _priorityText;
    private bool _enabled;
    private int _fullscreenMode;

    public RuleEditorViewModel(AdaptiveRule rule)
    {
        _source = rule.Clone();
        Id = rule.Id;
        _enabled = rule.Enabled;
        _processName = rule.Conditions.ProcessName ?? string.Empty;
        _profileName = rule.ProfileName;
        _priorityText = rule.Priority.ToString(CultureInfo.InvariantCulture);
        _fullscreenMode = rule.Conditions.Fullscreen switch { true => 1, false => 2, _ => 0 };
    }

    public string Id { get; }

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

    public string ProcessName
    {
        get => _processName;
        set
        {
            if (_processName == value)
            {
                return;
            }

            _processName = value;
            OnPropertyChanged();
        }
    }

    public string ProfileName
    {
        get => _profileName;
        set
        {
            if (_profileName == value)
            {
                return;
            }

            _profileName = value;
            OnPropertyChanged();
        }
    }

    public string PriorityText
    {
        get => _priorityText;
        set
        {
            if (_priorityText == value)
            {
                return;
            }

            _priorityText = value;
            OnPropertyChanged();
        }
    }

    public int FullscreenMode
    {
        get => _fullscreenMode;
        set
        {
            if (_fullscreenMode == value)
            {
                return;
            }

            _fullscreenMode = value;
            OnPropertyChanged();
        }
    }

    public AdaptiveRule Build(int priority)
    {
        var rule = _source.Clone();
        rule.Id = Id;
        rule.Enabled = Enabled;
        rule.Priority = priority;
        rule.ProfileName = ProfileName.Trim();
        rule.Conditions.ProcessName = ProcessName.Trim();
        rule.Conditions.Fullscreen = FullscreenMode switch { 1 => true, 2 => false, _ => null };
        return rule;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? name = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

public sealed class AmbientCurveEditorViewModel : INotifyPropertyChanged
{
    private string _label;
    private string _minText;
    private string _maxText;
    private string _responseText;

    public AmbientCurveEditorViewModel(string key, string label, AmbientCurve? curve)
    {
        Key = key;
        _label = label;
        IsExplicit = curve is not null;
        var source = curve ?? new AmbientCurve();
        _minText = source.MinPercent.ToString(CultureInfo.InvariantCulture);
        _maxText = source.MaxPercent.ToString(CultureInfo.InvariantCulture);
        _responseText = source.Response.ToString("0.###", CultureInfo.InvariantCulture);
    }

    public string Key { get; }

    public bool IsExplicit { get; }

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

    public string MinText
    {
        get => _minText;
        set
        {
            if (_minText == value)
            {
                return;
            }

            _minText = value;
            OnPropertyChanged();
        }
    }

    public string MaxText
    {
        get => _maxText;
        set
        {
            if (_maxText == value)
            {
                return;
            }

            _maxText = value;
            OnPropertyChanged();
        }
    }

    public string ResponseText
    {
        get => _responseText;
        set
        {
            if (_responseText == value)
            {
                return;
            }

            _responseText = value;
            OnPropertyChanged();
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? name = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
