using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Rigidbody))]
public class DroneController : MonoBehaviour
{
    public enum FlightMode { Angle, Acro }
    public FlightMode mode = FlightMode.Angle;

    [Header("Thrust")]
    [Tooltip("Max thrust as a multiple of weight. 2 = hover at mid-stick.")]
    public float thrustToWeight = 2f;

    [Header("Rates (deg/sec at full stick)")]
    public float pitchRate = 400f;
    public float rollRate = 400f;
    public float yawRate = 200f;

    [Header("Feel")]
    [Range(0f, 1f)] public float expo = 0.4f;
    public float rateResponse = 15f;      // how hard it chases the target rotation rate

    [Header("Angle Mode")]
    public float maxTiltAngle = 45f;
    public float levelStrength = 8f;

    Rigidbody rb;
    InputAction throttleA, yawA, pitchA, rollA, modeA;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();

        throttleA = MakeAxis("<Gamepad>/leftStick/y",  "<Keyboard>/leftCtrl", "<Keyboard>/space");
        yawA      = MakeAxis("<Gamepad>/leftStick/x",  "<Keyboard>/q",        "<Keyboard>/e");
        pitchA    = MakeAxis("<Gamepad>/rightStick/y", "<Keyboard>/w",        "<Keyboard>/s");
        rollA     = MakeAxis("<Gamepad>/rightStick/x", "<Keyboard>/a",        "<Keyboard>/d");

        modeA = new InputAction(type: InputActionType.Button);
        modeA.AddBinding("<Gamepad>/dpad/up");
        modeA.AddBinding("<Keyboard>/m");
        modeA.performed += _ => mode = mode == FlightMode.Angle ? FlightMode.Acro : FlightMode.Angle;
    }

    InputAction MakeAxis(string gamepad, string negKey, string posKey)
    {
        var a = new InputAction(type: InputActionType.Value);
        a.AddBinding(gamepad);
        a.AddCompositeBinding("1DAxis").With("Negative", negKey).With("Positive", posKey);
        return a;
    }

    void OnEnable()
    {
        throttleA.Enable(); yawA.Enable(); pitchA.Enable(); rollA.Enable(); modeA.Enable();
    }

    void OnDisable()
    {
        throttleA.Disable(); yawA.Disable(); pitchA.Disable(); rollA.Disable(); modeA.Disable();
    }

    float Expo(float v) => (1f - expo) * v + expo * v * v * v;

    void FixedUpdate()
    {
        float thr   = throttleA.ReadValue<float>();
        float yawIn = Expo(yawA.ReadValue<float>());
        float pitIn = Expo(pitchA.ReadValue<float>());
        float rolIn = Expo(rollA.ReadValue<float>());

        // ---- Thrust ----
        float throttle01 = (thr + 1f) * 0.5f;
        float maxThrust = rb.mass * Physics.gravity.magnitude * thrustToWeight;
        rb.AddForce(transform.up * throttle01 * maxThrust, ForceMode.Force);

        // ---- Desired angular velocity (local space, rad/s) ----
        Vector3 desiredLocal;

        if (mode == FlightMode.Acro)
        {
            desiredLocal = new Vector3(
                pitIn * pitchRate,
                yawIn * yawRate,
               -rolIn * rollRate) * Mathf.Deg2Rad;
        }
        else
        {
            // Keep current heading, tilt by stick
            Quaternion heading = Quaternion.Euler(0f, rb.rotation.eulerAngles.y, 0f);
            Quaternion target = heading * Quaternion.Euler(pitIn * maxTiltAngle, 0f, -rolIn * maxTiltAngle);

            Quaternion delta = target * Quaternion.Inverse(rb.rotation);
            delta.ToAngleAxis(out float angle, out Vector3 axis);
            if (angle > 180f) angle -= 360f;

            Vector3 worldAV = axis * (angle * Mathf.Deg2Rad * levelStrength);
            desiredLocal = transform.InverseTransformDirection(worldAV);
            desiredLocal.y = yawIn * yawRate * Mathf.Deg2Rad;   // yaw stays rate-based
        }

        // ---- Chase the desired rotation rate ----
        Vector3 currentLocal = transform.InverseTransformDirection(rb.angularVelocity);
        Vector3 error = desiredLocal - currentLocal;
        rb.AddRelativeTorque(error * rateResponse, ForceMode.Acceleration);
    }
}