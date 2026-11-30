using System;
using UnityEngine;

[DisallowMultipleComponent]
public class Apple : MonoBehaviour, CollectableItems
{
    public static event Action OnAppleCollected;
    [Min(0)] public int healthIncrease = 20;
    private bool collected;

    public bool TryCollect()
    {
        if (collected || !isActiveAndEnabled) return false;
        collected = true;
        gameObject.SetActive(false);
        OnAppleCollected?.Invoke();

        Destroy(gameObject);
        return true;
    }

    // Preserves existing animation and UnityEvent bindings.
    public void Collector() => TryCollect();
}
