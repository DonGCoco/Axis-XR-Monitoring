using System;

// Device-independent progression. Walking/being near a target alone never
// completes the tutorial: the scanner must identify the selected camera.
public sealed class NavigationTutorialProgress
{
    public enum Stage { Prepare, Target, Walking, Complete }
    public const int StepCount = 4;
    public string CameraId { get; }
    public Stage Current { get; private set; }

    public NavigationTutorialProgress(string cameraId, Stage stage = Stage.Prepare)
    {
        if (string.IsNullOrWhiteSpace(cameraId))
            throw new ArgumentException("A navigation target is required.", nameof(cameraId));
        if (stage < Stage.Prepare || stage > Stage.Complete)
            throw new ArgumentOutOfRangeException(nameof(stage));
        CameraId = cameraId.Trim();
        Current = stage;
    }

    public bool CanAdvance(bool mapReady, bool positionReady)
    {
        return Current == Stage.Prepare ? mapReady :
            Current == Stage.Target && mapReady && positionReady;
    }

    public bool TryAdvance(bool mapReady, bool positionReady)
    {
        if (!CanAdvance(mapReady, positionReady)) return false;
        Current = (Stage)((int)Current + 1);
        return true;
    }

    public bool TryConfirmCamera(string cameraId)
    {
        if (Current != Stage.Walking ||
            !string.Equals(CameraId, cameraId?.Trim(), StringComparison.Ordinal))
            return false;
        Current = Stage.Complete;
        return true;
    }
}
