using UnityEngine;
using UnityEngine.InputSystem;

public class Script_Moves : MonoBehaviour
{
    [Header("InputSystem")]
    [SerializeField] InputActionReference moveValues;
    [SerializeField] InputActionReference mLook;

    [Header("Camera")]
    [SerializeField] Transform cameraTransform;

    [Header("Speeds")]
    [SerializeField] float speed = 3.5f;
    [SerializeField] float rotSpeed = 0.1f;
    [SerializeField] float gravity = -9.8f;

    CharacterController characterController;
    float verticalVelocity;
    float cameraRot = 0f;

    private void Start()
    {
        characterController = GetComponent<CharacterController>();
        SetCursorLocked(true);
    }

    private void OnEnable()
    {
        moveValues.action.Enable();
        mLook.action.Enable();
    }

    private void OnDisable()
    {
        moveValues.action.Disable();
        mLook.action.Disable();
    }

    void RotatePlayer(Vector2 look)
    {
        transform.Rotate(Vector3.up * (look.x * rotSpeed));

        cameraRot -= look.y * rotSpeed;
        cameraRot = Mathf.Clamp(cameraRot, -75f, 75f);
        cameraTransform.localRotation = Quaternion.Euler(cameraRot, 0f, 0f);
    }

    void Update()
    {
        if (PauseManager.IsPaused) return;
        if (!HouseInput.GameplayActive)
        {
            if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) SetCursorLocked(true);
            return;
        }
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame && PauseManager.Instance == null)
        {
            SetCursorLocked(false);
            return;
        }

        RotatePlayer(mLook.action.ReadValue<Vector2>());

        Vector2 moveTo = moveValues.action.ReadValue<Vector2>();
        Vector3 direction = transform.right * moveTo.x + transform.forward * moveTo.y;

        if (characterController.isGrounded && verticalVelocity < 0f)
            verticalVelocity = -2f;
        verticalVelocity += gravity * Time.deltaTime;

        Vector3 finalMove = direction * speed + Vector3.up * verticalVelocity;
        characterController.Move(finalMove * Time.deltaTime);
    }

    static void SetCursorLocked(bool locked)
    {
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }
}
