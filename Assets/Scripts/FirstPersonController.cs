using UnityEngine;

[RequireComponent(typeof(CharacterController))]
public class FirstPersonController : MonoBehaviour
{
    public Transform cameraPivot;

    public float walkSpeed = 3.5f;
    public float sprintSpeed = 5.5f;
    public float jumpHeight = 0.9f;
    public float gravity = -20f;

    [Header("Boost (new fields, so scenes saved with the old numbers get them too)")]
    public float sprintMultiplier = 2f;
    public float jumpMultiplier = 2f;

    [Header("Coyote time")]
    public float coyoteTime = 0.12f;

    [Header("Sounds (footsteps.wav and jump.wav, found by HouseAudio)")]
    [Range(0f, 1f)] public float footstepVolume = 0.6f;
    public float walkStepInterval = 0.5f;
    public float sprintStepInterval = 0.3f;

    public float mouseSensitivity = 0.12f;

    [Header("VR comfort")]
    public float snapTurnAngle = 30f;
    public bool vrJump = true;
    public bool vrSprint = true;

    public bool mouseTurnInVR = true;

    CharacterController cc;
    AudioSource stepSource;
    float nextStep;
    float pitch;
    float verticalVelocity;
    float coyoteTimer;
    bool grounded;

    public bool IsLocked => HouseInput.GameplayActive;

    public bool IsGrounded => grounded;
    public bool CoyoteActive => coyoteTimer > 0f;

    void Awake()
    {
        cc = GetComponent<CharacterController>();
        stepSource = gameObject.AddComponent<AudioSource>();
        stepSource.playOnAwake = false;
        stepSource.spatialBlend = 0f;
        SetCursorLocked(true);
    }

    void OnDisable() { if (stepSource != null) stepSource.Stop(); }

    void Update()
    {
        if (PauseManager.IsPaused) { StopSteps(); return; }
        if (!IsLocked)
        {
            StopSteps();
            if (HouseInput.ClickPressed()) SetCursorLocked(true);
            return;
        }
        if (HouseInput.EscapePressed() && PauseManager.Instance == null)
        {
            StopSteps();
            SetCursorLocked(false);
            return;
        }

        if (VRMode.Active)
        {
            HouseInput.VRJumpEnabled = vrJump;
            HouseInput.VRSprintEnabled = vrSprint;
            int snap = HouseInput.SnapTurn();
            if (snap != 0 && VRPlayerRig.Instance != null && VRPlayerRig.Instance.Head != null)
                transform.RotateAround(VRPlayerRig.Instance.Head.position, Vector3.up, snap * snapTurnAngle);
            if (mouseTurnInVR && VRPlayerRig.Instance != null && VRPlayerRig.Instance.Head != null)
            {
                float yaw = HouseInput.Look().x * mouseSensitivity;
                if (Mathf.Abs(yaw) > 0.0001f) transform.RotateAround(VRPlayerRig.Instance.Head.position, Vector3.up, yaw);
            }
        }
        else
        {
            Vector2 look = HouseInput.Look() * mouseSensitivity;
            transform.Rotate(0f, look.x, 0f);
            pitch = Mathf.Clamp(pitch - look.y, -85f, 85f);
            if (cameraPivot != null) cameraPivot.localEulerAngles = new Vector3(pitch, 0f, 0f);
        }

        Vector2 input = HouseInput.Move();
        float speed = HouseInput.Sprint() ? sprintSpeed * sprintMultiplier : walkSpeed;

        Vector3 fwd = transform.forward, right = transform.right;
        if (VRMode.Active && VRPlayerRig.Instance != null && VRPlayerRig.Instance.Head != null)
        {
            Transform hd = VRPlayerRig.Instance.Head;
            Vector3 f = Vector3.ProjectOnPlane(hd.forward, Vector3.up);
            if (f.sqrMagnitude > 0.001f)
            {
                fwd = f.normalized;
                right = Vector3.Cross(Vector3.up, fwd);
            }
        }
        Vector3 horizontal = (right * input.x + fwd * input.y) * speed;

        if (grounded && verticalVelocity < 0f) verticalVelocity = -2f;

        if (grounded) coyoteTimer = coyoteTime;
        else coyoteTimer -= Time.deltaTime;

        if ((grounded || coyoteTimer > 0f) && HouseInput.JumpPressed())
        {
            verticalVelocity = Mathf.Sqrt(jumpHeight * jumpMultiplier * -2f * gravity);
            coyoteTimer = 0f;
            HouseAudio.PlayJump(transform.position);
        }
        verticalVelocity += gravity * Time.deltaTime;

        cc.Move((horizontal + Vector3.up * verticalVelocity) * Time.deltaTime);
        grounded = cc.isGrounded;

        Footsteps(input.sqrMagnitude > 0.01f && grounded, HouseInput.Sprint());
    }

    void Footsteps(bool moving, bool sprinting)
    {
        var clip = HouseAudio.Instance != null ? HouseAudio.Instance.footstepsClip : null;
        if (clip == null || !moving) { StopSteps(); return; }

        if (clip.length >= 1f)
        {
            if (stepSource.clip != clip) { stepSource.Stop(); stepSource.clip = clip; }
            stepSource.loop = true;
            stepSource.volume = footstepVolume;
            stepSource.pitch = sprinting ? 1.4f : 1f;
            if (!stepSource.isPlaying) stepSource.Play();
        }
        else if (Time.time >= nextStep)
        {
            stepSource.loop = false;
            nextStep = Time.time + (sprinting ? sprintStepInterval : walkStepInterval);
            stepSource.pitch = Random.Range(0.92f, 1.08f);
            stepSource.PlayOneShot(clip, footstepVolume);
        }
    }

    void StopSteps()
    {
        if (stepSource != null && stepSource.loop && stepSource.isPlaying) stepSource.Stop();
        nextStep = 0f;
    }

    static void SetCursorLocked(bool locked)
    {
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }
}
