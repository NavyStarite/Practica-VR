using UnityEngine;

public class InteractableRelay : MonoBehaviour, IInteractable
{
    public MonoBehaviour target;

    IInteractable Target => target as IInteractable;

    public string Prompt => Target != null ? Target.Prompt : "";

    public void Interact(Transform player)
    {
        if (Target != null) Target.Interact(player);
    }
}
