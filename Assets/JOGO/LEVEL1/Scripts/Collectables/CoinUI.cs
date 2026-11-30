using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

public class CoinUI : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI coinText;
    private Collector source;

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
        Bind();
    }

    private void Start() => Bind();

    private void OnSceneLoaded(UnityEngine.SceneManagement.Scene scene, LoadSceneMode mode) => Bind();

    private void Bind()
    {
        Collector next = PlayerCombat.instance != null ? PlayerCombat.instance.GetComponent<Collector>() : null;
        if (source != next)
        {
            if (source != null) source.CoinsChanged -= UpdateCoinUI;
            source = next;
            if (source != null) source.CoinsChanged += UpdateCoinUI;
        }
        UpdateCoinUI(source != null ? source.CoinCount : 0);
    }

    private void UpdateCoinUI(int count)
    {
        if (coinText != null) coinText.SetText(" x {0}", count);
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        if (source != null) source.CoinsChanged -= UpdateCoinUI;
        source = null;
    }
}
