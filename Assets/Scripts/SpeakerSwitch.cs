using UnityEngine;

public class SpeakerSwitch : MonoBehaviour, IInteractable
{
    public bool playClick = true;

    public string Prompt
    {
        get
        {
            var audio = HouseAudio.Instance;
            return audio == null || audio.MusicOn ? "Turn music off" : "Turn music on";
        }
    }

    public void Interact(Transform player)
    {
        var audio = HouseAudio.Instance;
        if (audio == null) return;
        if (playClick) HouseAudio.PlayClick(transform.position);
        audio.ToggleMusic();
    }
}
