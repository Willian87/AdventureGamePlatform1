using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Owns lives and pickup progress for its player.</summary>
[DisallowMultipleComponent]
public class Collector : MonoBehaviour
{
    [Min(1)] [SerializeField] private int coinsNeededForHealthIncrease = 15;
    [Min(1)] [SerializeField] private int startingLives = 3;
    [SerializeField] private GameOverManager gameOverManager;
    [Min(0f)] [SerializeField] private float gameOverCount;
    public static event Action OnCoinCountReset;
    public event Action<int> CoinsChanged;
    public event Action<int> LivesChanged;
    public int CoinCount => coinCount;
    public int Lives => heartCount;

    private int coinCount;
    private int heartCount;
    private PlayerCombat playerCombat;
    private HeartUI heartUI;
    private Coroutine gameOverRoutine;

    private void Awake()
    {
        playerCombat = GetComponent<PlayerCombat>();
        heartCount = Mathf.Max(1, startingLives);
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void Start() => BindSceneReferences();

    private void OnSceneLoaded(UnityEngine.SceneManagement.Scene scene, LoadSceneMode mode)
    {
        if (playerCombat != PlayerCombat.instance) return;
        BindSceneReferences();
    }

    private void BindSceneReferences()
    {
        if (gameOverManager == null) gameOverManager = FindObjectOfType<GameOverManager>(true);
        heartUI = PersistentGameplayUI.FindHUD<HeartUI>();
        UpdateHeartUI();
    }

    public void ResetLives()
    {
        CancelGameOver();
        heartCount = Mathf.Max(1, startingLives);
        coinCount = 0;
        OnCoinCountReset?.Invoke();
        CoinsChanged?.Invoke(coinCount);
        UpdateHeartUI();
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (playerCombat == null || !playerCombat.isActiveAndEnabled || playerCombat.IsDead || Time.timeScale <= 0f) return;
        CollectableItems pickup = collision.GetComponentInParent<CollectableItems>();
        if (pickup == null || !pickup.TryCollect()) return;
        if (pickup is Coins coins)
        {
            coinCount++;
            if (coinCount >= coinsNeededForHealthIncrease && playerCombat.currentHealth < playerCombat.maxHealth)
            {
                playerCombat.IncreaseHealth(coins.healthIncrease);
                coinCount = 0;
                OnCoinCountReset?.Invoke();
            }
            CoinsChanged?.Invoke(coinCount);
        }
        else if (pickup is Heart)
        {
            if (heartCount < int.MaxValue) heartCount++;
            UpdateHeartUI();
        }
        else if (pickup is Apple apple) playerCombat.IncreaseHealth(apple.healthIncrease);
    }

    public void DecreaseHeartCount()
    {
        if (heartCount <= 0) return;
        heartCount--;
        UpdateHeartUI();
        if (heartCount == 0 && gameOverRoutine == null) gameOverRoutine = StartCoroutine(GameOver());
    }

    public int GetHeartCount() => heartCount;

    private void UpdateHeartUI()
    {
        if (heartUI != null) heartUI.SetHeartCount(heartCount);
        LivesChanged?.Invoke(heartCount);
    }

    private IEnumerator GameOver()
    {
        yield return new WaitForSeconds(Mathf.Max(0f, gameOverCount));
        if (gameOverManager == null) BindSceneReferences();
        if (gameOverManager != null) gameOverManager.TriggerGameOver();
        else Debug.LogError("No GameOverManager is available for this level.", this);
        gameOverRoutine = null;
    }

    private void CancelGameOver()
    {
        if (gameOverRoutine != null) StopCoroutine(gameOverRoutine);
        gameOverRoutine = null;
    }

    private void OnDisable() => CancelGameOver();

    private void OnDestroy() => SceneManager.sceneLoaded -= OnSceneLoaded;

    private void OnValidate()
    {
        startingLives = Mathf.Max(1, startingLives);
        coinsNeededForHealthIncrease = Mathf.Max(1, coinsNeededForHealthIncrease);
        gameOverCount = Mathf.Max(0f, gameOverCount);
    }
}
