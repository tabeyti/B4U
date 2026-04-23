using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using ReactiveUI.SourceGenerators;

namespace B4U.ViewModels;

public abstract partial class TreeItemBase : ViewModelBase
{
    [Reactive] private bool _isExpanded = false;
    [Reactive] private bool _hasChildren = false;
    [Reactive] private bool _hasLoadedChildren = false;
    [Reactive] private string _path = string.Empty;
    [Reactive] private string _name = string.Empty;
    [Reactive] private bool _isRoot = false;
}
