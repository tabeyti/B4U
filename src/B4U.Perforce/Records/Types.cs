using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace B4U.Perforce.Records;

public enum ActionType
{
    All,
    Add,
    Edit,
    Delete,
    Branch,
    MoveAdd,
    MoveDelete,
    Integrate,
    Import,
    Purge,
    Archive
}

public static class Types
{
    public static IReadOnlyList<string> ActionNames => 
        Enum.GetNames(typeof(ActionType));
}