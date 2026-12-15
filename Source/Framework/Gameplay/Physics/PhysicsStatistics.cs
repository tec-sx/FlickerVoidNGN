namespace Straylight.Framework.Gameplay.Physics;

/// <summary>What the last <see cref="PhysicsManager.Step"/> did.</summary>
public struct PhysicsStatistics
{
    public int Bodies;
    public int Awake;
    public int Triggers;
    public int Joints;
    public int Steps;

    /// <summary>Whether the last step ran Jolt's jobs on the Engine's workers rather than on the caller alone.</summary>
    public bool Parallel;

    /// <summary>The whole of the last <see cref="PhysicsManager.Step"/> call.</summary>
    public double StepMilliseconds;

    /// <summary>The part of it spent in Jolt's update.</summary>
    public double SimulateMilliseconds;
}
