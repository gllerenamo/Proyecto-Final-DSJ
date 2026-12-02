using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

/// Reglas mínimas de un nivel: entregar N pedidos antes de que venza el temporizador.
/// No dibuja UI; el HUD se suscribe a sus eventos. La carga del siguiente nivel (HU-14)
/// queda expuesta en LoadNextLevel() para la integración.
[DefaultExecutionOrder(-50)]
public class LevelManager : MonoBehaviour
{
    public enum LevelState { Playing, Completed, Failed }

    [Header("Nivel")]
    [SerializeField] private string levelDisplayName = "Nivel 1 · Centro Histórico";
    [SerializeField] private int deliveriesToComplete = 3;
    [SerializeField] private float nextOrderDelay = 1.5f;

    [Header("Referencias")]
    [SerializeField] private OrderManager orderManager;

    [Header("Escenas")]
    [SerializeField] private string mainMenuScene = "MainMenu";
    [Tooltip("Vacío si aún no existe el siguiente nivel")]
    [SerializeField] private string nextLevelScene = "";

    [Header("Demo")]
    [SerializeField] private Transform demoSpawn;
    [SerializeField] private Transform demoDestination;
    [SerializeField] private GameObject demoMarker;
    [SerializeField] private string demoHint;

    private static bool demoMode;
    private static UnityEngine.Random.State campaignRandomState;

    public string LevelDisplayName => levelDisplayName;
    public int DeliveriesDone { get; private set; }
    public int DeliveriesToComplete => IsDemo ? 1 : deliveriesToComplete;
    public LevelState State { get; private set; } = LevelState.Playing;
    public bool HasNextLevel => !string.IsNullOrEmpty(nextLevelScene);
    public bool IsDemo => demoMode && demoDestination != null;
    public string DemoHint => demoHint;

    public event Action<int, int> OnDeliveriesChanged;
    public event Action OnLevelCompleted;
    public event Action OnLevelFailed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetDemoMode() => demoMode = false;

    public static void SetDemoMode(bool enabled)
    {
        if (demoMode == enabled) return;
        if (enabled) campaignRandomState = UnityEngine.Random.state;
        else UnityEngine.Random.state = campaignRandomState;
        demoMode = enabled;
    }

    private void Awake()
    {
        if (orderManager == null) orderManager = FindFirstObjectByType<OrderManager>();
        // El menú o un nivel anterior pudo dejar el tiempo congelado.
        Time.timeScale = 1f;

        if (!IsDemo) return;
        UnityEngine.Random.InitState(2026 + gameObject.scene.buildIndex);
        orderManager.ConfigureDemo(demoDestination, 90f);
        if (demoMarker != null) demoMarker.SetActive(true);
        if (demoSpawn == null) return;
        var player = GameObject.FindGameObjectWithTag("Player");
        if (player != null)
        {
            player.transform.position = demoSpawn.position;
            if (player.TryGetComponent(out Rigidbody2D body)) body.position = demoSpawn.position;
        }
    }

    private void OnEnable()
    {
        if (orderManager == null) return;
        orderManager.OnOrderDelivered += HandleOrderDelivered;
        orderManager.OnOrderExpired += HandleOrderExpired;
    }

    private void OnDisable()
    {
        if (orderManager == null) return;
        orderManager.OnOrderDelivered -= HandleOrderDelivered;
        orderManager.OnOrderExpired -= HandleOrderExpired;
    }

    private void Start()
    {
        OnDeliveriesChanged?.Invoke(DeliveriesDone, DeliveriesToComplete);
    }

    private void Update()
    {
        if (!IsDemo) return;
        if (Input.GetKeyDown(KeyCode.Escape)) GoToMainMenu();
        else if (Input.GetKeyDown(KeyCode.R)) RestartLevel();
    }

    private void HandleOrderDelivered()
    {
        if (State != LevelState.Playing) return;

        DeliveriesDone++;
        OnDeliveriesChanged?.Invoke(DeliveriesDone, DeliveriesToComplete);

        if (DeliveriesDone >= DeliveriesToComplete)
        {
            EndLevel(LevelState.Completed);
            return;
        }

        StartCoroutine(NextOrderAfterDelay());
    }

    private void HandleOrderExpired()
    {
        if (State != LevelState.Playing) return;
        EndLevel(LevelState.Failed);
    }

    private IEnumerator NextOrderAfterDelay()
    {
        yield return new WaitForSeconds(nextOrderDelay);
        if (State == LevelState.Playing) orderManager.GenerateNewOrder();
    }

    private void EndLevel(LevelState result)
    {
        State = result;
        Time.timeScale = 0f;
        if (result == LevelState.Completed) OnLevelCompleted?.Invoke();
        else OnLevelFailed?.Invoke();
    }

    public void RestartLevel() => LoadScene(SceneManager.GetActiveScene().name);

    public void GoToMainMenu() => LoadScene(mainMenuScene);

    public void LoadNextLevel()
    {
        if (HasNextLevel) LoadScene(nextLevelScene);
    }

    private static void LoadScene(string sceneName)
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(sceneName);
    }
}
