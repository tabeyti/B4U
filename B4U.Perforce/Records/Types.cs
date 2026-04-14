using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace B4U.Perforce.Records;

public enum ActionType
{
    All,
    Add,
    Delete,
    Edit,
    Integrate,
    Branch
}

public static class Types
{
    public static IReadOnlyList<string> ActionNames => 
        Enum.GetNames(typeof(ActionType));
}