using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Xml.Linq;
using ReactiveUI.SourceGenerators;

namespace B4U.ViewModels;

/// <summary>
/// Connection configuration information
/// </summary>
public partial class ConnectionInfo : ViewModelBase
{
    [Reactive] private string _name = string.Empty;
    [Reactive] private string _port = string.Empty;
    [Reactive] private string _user = string.Empty;
    [Reactive] private string _client = string.Empty;
    [Reactive] private string? _password;
    [Reactive] private bool _isActive;

    public ConnectionInfo() { }

    public ConnectionInfo(string name, string port, string user, string client, string? password)
    {
        Name = name;
        Port = port;
        User = user;
        Client = client;
        Password = password;
    }

    public string DisplayName => $"{Name} ({User}@{Port})";
}
