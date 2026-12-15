using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using Lighter.Models;

namespace Lighter.ViewModels;

public sealed class WorkspaceEditorViewModel : INotifyPropertyChanged
{
    private string _name;
    private string _topologySignature;

    public WorkspaceEditorViewModel(Workspace workspace, IEnumerable<(string Key, string Label)> availableTargets)
    {
        Id = workspace.Id;
        _name = workspace.Name;
        _topologySignature = workspace.TopologySignature;
        Targets = new ObservableCollection<WorkspaceTargetEditor>();

        foreach (var pair in workspace.Targets)
        {
            workspace.LinkGroupByMonitor.TryGetValue(pair.Key, out var linkGroup);
            Targets.Add(new WorkspaceTargetEditor(
                pair.Key,
                LabelFor(pair.Key, availableTargets),
                pair.Value,
                linkGroup ?? string.Empty));
        }

        EnsureTargets(availableTargets);
    }

    public string Id { get; }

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

    public string TopologySignature
    {
        get => _topologySignature;
        set
        {
            if (_topologySignature == value)
            {
                return;
            }

            _topologySignature = value;
            OnPropertyChanged();
        }
    }

    public ObservableCollection<WorkspaceTargetEditor> Targets { get; }

    public void EnsureTargets(IEnumerable<(string Key, string Label)> availableTargets)
    {
        foreach (var target in availableTargets)
        {
            foreach (var existing in Targets.Where(existing =>
                         string.Equals(existing.Key, target.Key, StringComparison.OrdinalIgnoreCase)))
            {
                existing.Label = target.Label;
            }

            if (Targets.Any(existing => string.Equals(existing.Key, target.Key, StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            Targets.Add(new WorkspaceTargetEditor(target.Key, target.Label, new DisplayTarget(), string.Empty));
        }
    }

    private static string LabelFor(string key, IEnumerable<(string Key, string Label)> availableTargets)
        => availableTargets.FirstOrDefault(target =>
            string.Equals(target.Key, key, StringComparison.OrdinalIgnoreCase)).Label ?? key;

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? name = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

public sealed class WorkspaceTargetEditor : INotifyPropertyChanged
{
    private string _label;
    private string _brightnessText;
    private string _warmthText;
    private string _contrastText;
    private int _gammaMode;
    private string _linkGroup;

    public WorkspaceTargetEditor(string key, string label, DisplayTarget? target, string linkGroup)
    {
        Key = key;
        _label = label;
        _brightnessText = target?.Brightness?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;
        _warmthText = target?.Warmth?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;
        _contrastText = target?.Contrast?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;
        _gammaMode = target?.GammaDimming switch { true => 1, false => 2, _ => 0 };
        _linkGroup = linkGroup;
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

    public string LinkGroup
    {
        get => _linkGroup;
        set
        {
            if (_linkGroup == value)
            {
                return;
            }

            _linkGroup = value;
            OnPropertyChanged();
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? name = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
