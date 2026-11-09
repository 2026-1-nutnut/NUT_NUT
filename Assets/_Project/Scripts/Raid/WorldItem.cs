using UnityEngine;

[DisallowMultipleComponent]
public sealed class WorldItem : MonoBehaviour
{
    [SerializeField] private ItemData item;

    public ItemData Item => item;

    public void RemoveFromWorld()
    {
        // Stop other queries seeing this item before deferred destruction finishes.
        gameObject.SetActive(false);
        Destroy(gameObject);
    }
}
