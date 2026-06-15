namespace ScreenCapHelper.Selection;

public enum SelectionCancellationReason
{
    Unspecified,
    Escape,
    RightClick,
    ZeroArea,
    Deactivated,
    FocusLost,
    MouseCaptureLost,
    AltF4,
    UnexpectedClose,
}
