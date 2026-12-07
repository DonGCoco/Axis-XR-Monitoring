using System;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;

public class AxisHealthMergeTests
{
    private Type CameraType => Type.GetType("CameraData, Assembly-CSharp", true);
    private Type TrackerType => Type.GetType("CameraIncidentTracker, Assembly-CSharp", true);
    private object Camera(string json) => JsonUtility.FromJson(json, CameraType);
    private object Invoke(object instance, string method, params object[] args) =>
        instance.GetType().GetMethod(method).Invoke(instance, args);
    private object Sample(string status, bool available = true) => Camera(
        "{\"cameraId\":\"CAM_001\",\"online\":true,\"status\":\"" + status +
        "\",\"imageHealthExpected\":true,\"imageHealthAvailable\":" + (available ? "true" : "false") + "}");

    [TestCase("image_blocked", "Image blocked")]
    [TestCase("image_redirected", "Camera view redirected")]
    [TestCase("image_blurred", "Image blurred")]
    [TestCase("image_underexposed", "Image too dark")]
    public void ProxyIssuesSurviveJsonParsingAndDriveWarning(string kind, string message)
    {
        object camera = Camera("{\"cameraId\":\"CAM_001\",\"online\":true,\"status\":\"HEALTHY\"," +
            "\"imageHealthExpected\":true,\"imageHealthAvailable\":true,\"issues\":[{\"type\":\"" +
            kind + "\",\"message\":\"" + message + "\",\"severity\":\"WARNING\",\"source\":\"AXISImageHealthAnalytics\"}]}");
        Invoke(camera, "NormalizeHealthStatus");
        Assert.That(CameraType.GetField("status").GetValue(camera), Is.EqualTo("WARNING"));
        var issues = (Array)CameraType.GetField("issues").GetValue(camera);
        Assert.That(issues.Length, Is.EqualTo(1));
        Assert.That(issues.GetValue(0).GetType().GetField("message").GetValue(issues.GetValue(0)), Is.EqualTo(message));
    }

    [Test] public void UnavailableStreamIsUnknownWhileOfflineStaysOffline()
    {
        object camera = Sample("HEALTHY", false);
        Invoke(camera, "NormalizeHealthStatus");
        Assert.That(CameraType.GetField("status").GetValue(camera), Is.EqualTo("UNKNOWN"));
        CameraType.GetField("online").SetValue(camera, false);
        Invoke(camera, "NormalizeHealthStatus");
        Assert.That(CameraType.GetField("status").GetValue(camera), Is.EqualTo("OFFLINE"));
    }

    [Test] public void PersistentFaultOnlyAlertsOnceAndStableRecoveryRearms()
    {
        object tracker = Activator.CreateInstance(TrackerType, new object[] { 2, 2 });
        object bad = Sample("WARNING"), good = Sample("HEALTHY");
        Assert.That(Invoke(tracker, "Observe", bad), Is.False);
        Assert.That(Invoke(tracker, "Observe", bad), Is.True);
        Invoke(tracker, "MarkPresented", "CAM_001");
        Assert.That(Invoke(tracker, "Observe", bad), Is.False);
        Invoke(tracker, "Observe", good);
        Invoke(tracker, "Observe", Sample("HEALTHY", false));
        Invoke(tracker, "Observe", good);
        Assert.That(Invoke(tracker, "Observe", bad), Is.False);
        Invoke(tracker, "Observe", good); Invoke(tracker, "Observe", good);
        Assert.That(Invoke(tracker, "Observe", bad), Is.False);
        Assert.That(Invoke(tracker, "Observe", bad), Is.True);
    }

    [Test] public void SavedIncidentRemainsSuppressedAfterRestart()
    {
        object tracker = Activator.CreateInstance(TrackerType, new object[] { 2, 2 });
        Invoke(tracker, "RestoreNotified", new object[] { new[] { "CAM_001" } });
        Assert.That(Invoke(tracker, "Observe", Sample("WARNING")), Is.False);
        Assert.That(Invoke(tracker, "Observe", Sample("WARNING")), Is.False);
    }
}
