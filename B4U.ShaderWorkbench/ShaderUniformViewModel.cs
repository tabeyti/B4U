using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;

namespace B4U.ShaderWorkbench;

/// <summary>Editable scalar uniform exposed by a shader.</summary>
public sealed class ShaderUniformViewModel : INotifyPropertyChanged
{
    private double _value;

    public ShaderUniformViewModel(
        string name,
        double value,
        double minimum,
        double maximum,
        string? uniformName = null,
        int componentIndex = 0,
        int componentCount = 1,
        bool hasExplicitRange = false,
        string group = B4U.Shaders.ShaderSourceAdapter.DefaultUniformGroup)
    {
        Name = name;
        UniformName = uniformName ?? name;
        ComponentIndex = componentIndex;
        ComponentCount = componentCount;
        _value = value;
        DefaultValue = value;
        Minimum = minimum;
        Maximum = maximum;
        HasExplicitRange = hasExplicitRange;
        Group = group;
        ResetCommand = new WorkbenchCommand(Reset);
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    public string Name { get; }
    public string UniformName { get; }
    public int ComponentIndex { get; }
    public int ComponentCount { get; }
    public double DefaultValue { get; }
    public double Minimum { get; }
    public double Maximum { get; }
    public bool HasExplicitRange { get; }
    public string Group { get; }
    public ICommand ResetCommand { get; }
    public string Definition => $"default {DefaultValue:0.####} · range {Minimum:0.####}…{Maximum:0.####} {(HasExplicitRange ? "(source)" : "(inferred)")}";
    public double Value
    {
        get => _value;
        set
        {
            double normalized = double.IsFinite(value)
                ? Math.Clamp(value, Minimum, Maximum)
                : DefaultValue;
            if (Math.Abs(_value - normalized) < 0.000001) return;
            _value = normalized;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Value)));
        }
    }

    public void Reset()
    {
        Value = DefaultValue;
    }
}
