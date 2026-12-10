using UnityEngine;

public class Interactor : MonoBehaviour
{
    public float reach = 2.5f;
    public LayerMask mask = ~0;

    public bool requireTag = true;
    public string interactableTag = "Interactable";

    IInteractable current;

    public string PromptText => current != null ? current.Prompt : null;

    public Vector3 PromptPoint { get; private set; }
    Transform playerRoot;
    ObjectHolder holder;
    FirstPersonController ownController;
    GUIStyle promptStyle;

    [Header("Crosshair")]
    public bool showCrosshair = true;
    public Color crosshairColor = new Color(1f, 1f, 1f, 0.9f);
    public Color crosshairEnemyColor = new Color(1f, 0.25f, 0.25f, 1f);
    public float crosshairSize = 9f;
    public float crosshairGap = 5f;
    public float crosshairThickness = 2f;

    GunController gun;
    bool overEnemy;

    void Awake()
    {
        var cc = GetComponentInParent<CharacterController>();
        playerRoot = cc != null ? cc.transform : transform.root;
        ownController = GetComponentInParent<FirstPersonController>();
        holder = GetComponent<ObjectHolder>();
        gun = GetComponent<GunController>();

        if (requireTag)
        {
            try { gameObject.CompareTag(interactableTag); }
            catch (UnityException)
            {
                Debug.LogError("Tag '" + interactableTag + "' does not exist. Run Tools > House > Set Up Scene, or add the tag in Project Settings > Tags and Layers. Interaction will ignore tags until then.");
                requireTag = false;
            }
        }
        if (ownController == null)
        {

            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }

    void Update()
    {
        current = null;
        GetAim(out Vector3 aimOrigin, out Vector3 aimDir);
        overEnemy = EnemyBase.FirstHit(aimOrigin, aimDir, 60f, 0f, out float enemyAt) != null
            && !Physics.Raycast(aimOrigin, aimDir, enemyAt, ~0, QueryTriggerInteraction.Ignore);
        if (ownController != null && !ownController.IsLocked) return;
        if (holder != null && (holder.IsHolding || holder.ChangedThisFrame)) return;

        if (Physics.Raycast(aimOrigin, aimDir, out RaycastHit hit, reach, mask, QueryTriggerInteraction.Ignore))
        {
            if (!requireTag || hit.collider.CompareTag(interactableTag))
                current = hit.collider.GetComponentInParent<IInteractable>();
            if (current != null) PromptPoint = hit.point;
        }

        if (current != null && HouseInput.InteractPressed())
        {
            current.Interact(playerRoot);
            if (VRHands.Instance != null) VRHands.Instance.Pulse(true, 0.35f, 0.06f);
        }
    }

    void GetAim(out Vector3 origin, out Vector3 direction)
    {
        if (VRHands.Instance != null && VRHands.Instance.RightRay(out origin, out direction)) return;
        origin = transform.position;
        direction = transform.forward;
    }

    void OnGUI()
    {
        if (VRMode.Active) return;
        UiScale.Begin();
        DrawGui();
        UiScale.End();
    }

    void DrawGui()
    {
        float cx = UiScale.Width * 0.5f;
        float cy = UiScale.Height * 0.5f;
        DrawCrosshair(cx, cy);

        if (current == null) return;
        if (promptStyle == null)
        {
            promptStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 22,
                fontStyle = FontStyle.Bold
            };
            promptStyle.normal.textColor = Color.white;
        }
        GUI.Label(new Rect(cx - 200f, cy + 20f, 400f, 36f), "[E] " + current.Prompt, promptStyle);
    }

    void DrawCrosshair(float cx, float cy)
    {
        if (!showCrosshair) return;
        if (!HouseInput.GameplayActive) return;
        if (PauseManager.IsPaused) return;
        if (PlayerHealth.Instance != null && PlayerHealth.Instance.IsDead) return;

        float open = gun != null ? gun.FireKick * 6f : 0f;
        float gap = crosshairGap + open;
        float len = crosshairSize, t = crosshairThickness;
        Color main = overEnemy ? crosshairEnemyColor : crosshairColor;

        DrawTicks(cx, cy, gap - 1f, len + 2f, t + 2f, new Color(0f, 0f, 0f, 0.65f));
        DrawTicks(cx, cy, gap, len, t, main);
        GUI.color = new Color(0f, 0f, 0f, 0.65f);
        GUI.DrawTexture(new Rect(cx - t, cy - t, t * 2f, t * 2f), Texture2D.whiteTexture);
        GUI.color = main;
        GUI.DrawTexture(new Rect(cx - t * 0.5f, cy - t * 0.5f, t, t), Texture2D.whiteTexture);
        GUI.color = Color.white;
    }

    static void DrawTicks(float cx, float cy, float gap, float len, float t, Color c)
    {
        GUI.color = c;
        var white = Texture2D.whiteTexture;
        GUI.DrawTexture(new Rect(cx - t * 0.5f, cy - gap - len, t, len), white);
        GUI.DrawTexture(new Rect(cx - t * 0.5f, cy + gap, t, len), white);
        GUI.DrawTexture(new Rect(cx - gap - len, cy - t * 0.5f, len, t), white);
        GUI.DrawTexture(new Rect(cx + gap, cy - t * 0.5f, len, t), white);
        GUI.color = Color.white;
    }
}
