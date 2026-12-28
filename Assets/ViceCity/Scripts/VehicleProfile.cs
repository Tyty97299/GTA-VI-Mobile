using UnityEngine;

/// <summary>Car class. Each class has its own weight, power, grip and body movement.</summary>
public enum VehicleClass
{
    Sedan,
    Sports,
    Heavy
}

/// <summary>
/// Tuning data for one car class. Made once at startup, so reading it allocates nothing.
/// Units: m/s, m/s^2, m/s^3, degrees, degrees/s.
/// </summary>
public struct VehicleProfile
{
    public float mass;
    public float maxSpeed;
    public float reverseSpeed;
    public float engineAccel;
    public float reverseAccel;
    public float brakeDecel;
    public float maxSteer;
    public float yawRate;
    public float highSpeedSteer;   // part of the turn rate kept at top speed (1 = no change)
    public float steerResponse;    // steering input units per second toward the target
    public float steerReturn;      // self-centre rate, steering input units per second
    public float gripRate;         // sideways speed removed per second
    public float maxGripAccel;     // most sideways grip the tyres can make (m/s^2)
    public float handbrakeGripRate;
    public float handbrakeMaxGrip;
    public float handbrakeDecel;
    public float driftYawBoost;    // extra turn rate while the handbrake is held
    public float tailKick;         // turn kick on handbrake entry (degrees/s)
    public float coastDecel;
    public float rollingDrag;
    public float yawResponse;      // how fast turn rate follows the target
    public float pitchPerAccel;    // body pitch degrees per m/s^2
    public float rollPerAccel;     // body roll degrees per m/s^2
    public float maxPitch;
    public float maxRoll;
    public float[] gearEnds;       // speed fraction where each gear ends
    public float[] gearTorque;     // torque multiplier per gear
    public float shiftTime;
    public float shiftCut;         // torque factor during a gear change

    private static readonly float[] SedanGears = { 0.19f, 0.38f, 0.60f, 0.82f, 1.01f };
    private static readonly float[] SedanTorque = { 1.85f, 1.5f, 1.25f, 1.05f, 0.95f };
    private static readonly float[] SportsGears = { 0.17f, 0.35f, 0.56f, 0.79f, 1.01f };
    private static readonly float[] SportsTorque = { 2.05f, 1.6f, 1.3f, 1.08f, 0.92f };
    private static readonly float[] HeavyGears = { 0.22f, 0.44f, 0.68f, 0.88f, 1.01f };
    private static readonly float[] HeavyTorque = { 2.2f, 1.65f, 1.3f, 1.1f, 0.95f };

    // Sedan: balanced daily driver. Easy grip, calm body, steady pull.
    public static readonly VehicleProfile Sedan = new VehicleProfile
    {
        mass = 1400f,
        maxSpeed = 32f,
        reverseSpeed = 8.5f,
        engineAccel = 5.4f,
        reverseAccel = 4.2f,
        brakeDecel = 19f,
        maxSteer = 32f,
        yawRate = 82f,
        highSpeedSteer = 0.48f,
        steerResponse = 5.5f,
        steerReturn = 10f,
        gripRate = 8.5f,
        maxGripAccel = 13.5f,
        handbrakeGripRate = 1.6f,
        handbrakeMaxGrip = 5.5f,
        handbrakeDecel = 8f,
        driftYawBoost = 0.55f,
        tailKick = 16f,
        coastDecel = 1.1f,
        rollingDrag = 0.2f,
        yawResponse = 9f,
        pitchPerAccel = 0.16f,
        rollPerAccel = 0.13f,
        maxPitch = 2.2f,
        maxRoll = 2.6f,
        gearEnds = SedanGears,
        gearTorque = SedanTorque,
        shiftTime = 0.16f,
        shiftCut = 0.45f
    };

    // Sports: light, quick, high grip, playful handbrake drift.
    public static readonly VehicleProfile Sports = new VehicleProfile
    {
        mass = 1180f,
        maxSpeed = 40f,
        reverseSpeed = 11f,
        engineAccel = 8.2f,
        reverseAccel = 5.8f,
        brakeDecel = 24f,
        maxSteer = 34f,
        yawRate = 100f,
        highSpeedSteer = 0.42f,
        steerResponse = 7f,
        steerReturn = 12f,
        gripRate = 9.5f,
        maxGripAccel = 17f,
        handbrakeGripRate = 1.35f,
        handbrakeMaxGrip = 4.5f,
        handbrakeDecel = 7f,
        driftYawBoost = 0.85f,
        tailKick = 26f,
        coastDecel = 1.0f,
        rollingDrag = 0.18f,
        yawResponse = 11f,
        pitchPerAccel = 0.14f,
        rollPerAccel = 0.10f,
        maxPitch = 2.4f,
        maxRoll = 2.8f,
        gearEnds = SportsGears,
        gearTorque = SportsTorque,
        shiftTime = 0.14f,
        shiftCut = 0.4f
    };

    // Heavy: big weight, strong low-end pull, slow steering, long braking, big body lean.
    public static readonly VehicleProfile Heavy = new VehicleProfile
    {
        mass = 2250f,
        maxSpeed = 25f,
        reverseSpeed = 7.5f,
        engineAccel = 3.6f,
        reverseAccel = 3.0f,
        brakeDecel = 15f,
        maxSteer = 28f,
        yawRate = 64f,
        highSpeedSteer = 0.5f,
        steerResponse = 4.2f,
        steerReturn = 7.5f,
        gripRate = 8f,
        maxGripAccel = 11.5f,
        handbrakeGripRate = 2.2f,
        handbrakeMaxGrip = 6.5f,
        handbrakeDecel = 10f,
        driftYawBoost = 0.35f,
        tailKick = 8f,
        coastDecel = 1.4f,
        rollingDrag = 0.26f,
        yawResponse = 6.5f,
        pitchPerAccel = 0.2f,
        rollPerAccel = 0.18f,
        maxPitch = 3f,
        maxRoll = 4f,
        gearEnds = HeavyGears,
        gearTorque = HeavyTorque,
        shiftTime = 0.22f,
        shiftCut = 0.5f
    };

    public static VehicleProfile Get(VehicleClass type)
    {
        switch (type)
        {
            case VehicleClass.Sedan: return Sedan;
            case VehicleClass.Heavy: return Heavy;
            default: return Sports;
        }
    }
}
