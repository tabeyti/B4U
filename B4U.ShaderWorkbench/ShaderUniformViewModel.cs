using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace B4U.ShaderWorkbench;

/// <summary>Editable scalar uniform exposed by a shader.</summary>
public sealed class ShaderUniformViewModel : INotifyPropertyChanged
{
    private double _value;

    public ShaderUniformViewModel(string name, double value, double minimum, double maximum, string? uniformName = null, int componentIndex = 0, int componentCount = 1)
    {
        Name = name;
        UniformName = uniformName ?? name;
        ComponentIndex = componentIndex;
        ComponentCount = componentCount;
        _value = value;
        Minimum = minimum;
        Maximum = maximum;
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    public string Name { get; }
    public string UniformName { get; }
    public int ComponentIndex { get; }
    public int ComponentCount { get; }
    public double Minimum { get; }
    public double Maximum { get; }
    public double Value
    {
        get => _value;
        set
        {
            if (Math.Abs(_value - value) < 0.000001) return;
            _value = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Value)));
        }
    }
}
