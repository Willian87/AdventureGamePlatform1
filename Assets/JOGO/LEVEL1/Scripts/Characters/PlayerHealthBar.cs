using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public class PlayerHealthBar : MonoBehaviour
{
    [SerializeField] private Slider slider;

    private void Awake()
    {
        if (slider == null) slider = GetComponentInChildren<Slider>(true);
        if (slider == null)
        {
            Debug.LogError("PlayerHealthBar requires a Slider reference.", this);
            enabled = false;
        }
    }

    public void SetMaxValue(int health)
    {
        if (slider == null) slider = GetComponentInChildren<Slider>(true);
        if (slider == null) return;
        slider.minValue = 0f;
        slider.maxValue = Mathf.Max(1, health);
        slider.SetValueWithoutNotify(slider.maxValue);
    }

    public void SetHealth(int health)
    {
        if (slider == null) return;
        slider.SetValueWithoutNotify(Mathf.Clamp(health, slider.minValue, slider.maxValue));
    }
}
