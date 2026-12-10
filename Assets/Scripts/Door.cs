using UnityEngine;

public class Door : MonoBehaviour, IInteractable
{
    public float openAngle = 90f;
    public float speed = 160f;
    public bool isOpen;

    Quaternion closedRotation;
    Quaternion targetRotation;
    Vector3 widthAxis = Vector3.right;

    public string Prompt => isOpen ? "Close door" : "Open door";

    void Awake()
    {
        closedRotation = transform.rotation;
        targetRotation = closedRotation;

        var r = GetComponent<Renderer>();
        if (r != null)
        {
            Vector3 w = r.bounds.center - transform.position;
            w.y = 0f;
            if (w.sqrMagnitude > 0.0001f) widthAxis = w.normalized;
        }

        if (GetComponent<Collider>() == null)
        {
            var mc = gameObject.AddComponent<MeshCollider>();
            mc.convex = true;
        }
    }

    public void Interact(Transform player)
    {
        if (isOpen)
        {
            targetRotation = closedRotation;
        }
        else
        {

            Vector3 normal = Vector3.Cross(Vector3.up, widthAxis).normalized;
            Vector3 toPlayer = player.position - transform.position;
            toPlayer.y = 0f;
            float side = Mathf.Sign(Vector3.Dot(toPlayer, normal));
            if (side == 0f) side = 1f;
            targetRotation = Quaternion.AngleAxis(-side * openAngle, Vector3.up) * closedRotation;
        }
        isOpen = !isOpen;
    }

    void Update()
    {
        if (transform.rotation != targetRotation)
            transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRotation, speed * Time.deltaTime);
    }
}
