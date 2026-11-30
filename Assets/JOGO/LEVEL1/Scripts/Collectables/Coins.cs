using System;
using UnityEngine;

[DisallowMultipleComponent]
public class Coins : MonoBehaviour, CollectableItems
{
    public static event Action OnCoinCollected;
    [Min(0)] public int healthIncrease = 20;
    private bool collected;

    public bool TryCollect()
    {
        if (collected || !isActiveAndEnabled) return false;
        collected = true;
        gameObject.SetActive(false);
        OnCoinCollected?.Invoke();
        if (SoundManagment.instance != null) SoundManagment.instance.Play("CoinCollected");
        Destroy(gameObject);
        return true;
    }

    // Preserves existing animation and UnityEvent bindings.
    public void Collector() => TryCollect();
}
