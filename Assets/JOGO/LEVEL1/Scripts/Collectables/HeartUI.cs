using TMPro;
using UnityEngine;

[DisallowMultipleComponent]
public class HeartUI : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI heartText;

    private void Awake()
    {
        if (heartText == null) heartText = GetComponentInChildren<TextMeshProUGUI>(true);
        if (heartText == null) Debug.LogError("HeartUI requires a text reference.", this);
    }

    public void SetHeartCount(int count)
    {
        if (heartText == null) heartText = GetComponentInChildren<TextMeshProUGUI>(true);
        if (heartText != null) heartText.SetText(" x {0}", Mathf.Max(0, count));
    }
}
