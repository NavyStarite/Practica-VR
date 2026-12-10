using UnityEngine;

public class LightSwitch : MonoBehaviour, IInteractable
{
    public string roomName = "";
    public Light[] lights;
    public Renderer[] bulbs;
    public bool startOn = false;
    [ColorUsage(false, true)]
    public Color emissionColor = new Color(1f, 0.85f, 0.55f) * 2f;
    public Transform rocker;

    public bool IsOn { get; private set; }
    public string Prompt
    {
        get
        {
            string room = string.IsNullOrEmpty(roomName) ? "" : roomName + " ";
            return IsOn ? "Turn " + room + "lights off" : "Turn " + room + "lights on";
        }
    }

    void Start()
    {
        Apply(startOn);
    }

    public void Interact(Transform player)
    {
        HouseAudio.PlayClick(transform.position);
        Apply(!IsOn);
    }

    void Apply(bool on)
    {
        IsOn = on;

        foreach (var l in lights)
            if (l != null) l.enabled = on;

        foreach (var r in bulbs)
        {
            if (r == null) continue;
            foreach (var m in r.materials)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", on ? emissionColor : Color.black);
            }
        }

        if (rocker != null)
            rocker.localRotation = Quaternion.Euler(on ? -15f : 15f, 0f, 0f);
    }
}
