using System.Windows.Input;

namespace Fastpad;

// Custom routed commands not covered by ApplicationCommands
public static class CustomCommands
{
    public static readonly RoutedCommand GoTo     = new("GoTo",     typeof(CustomCommands));
    public static readonly RoutedCommand FindNext = new("FindNext", typeof(CustomCommands));
    public static readonly RoutedCommand TimeDate = new("TimeDate", typeof(CustomCommands));
}
