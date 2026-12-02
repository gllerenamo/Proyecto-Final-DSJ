using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Menú de inicio de 'Delivery Arequipeño' (escena MainMenu).
/// 'Jugar' carga el primer nivel; 'Salir' cierra el juego.
/// </summary>
public class MainMenuUI : MonoBehaviour
{
    [System.Serializable]
    private struct DemoLevel
    {
        public Button button;
        public string scene;
    }

    [Header("Referencias de UI")]
    [SerializeField] private Button playButton;
    [SerializeField] private Button quitButton;
    [SerializeField] private DemoLevel[] demoLevels;

    [Header("Configuración")]
    [SerializeField] private string firstLevelScene = "Nivel1";

    [Tooltip("Permite presionar Enter o Espacio para comenzar")]
    [SerializeField] private bool allowKeyboardStart = true;

    private bool loading;

    private void Awake()
    {
        Time.timeScale = 1f;
        LevelManager.SetDemoMode(false);

        if (playButton != null) playButton.onClick.AddListener(StartGame);
        if (quitButton != null) quitButton.onClick.AddListener(QuitGame);
        if (demoLevels == null) return;
        foreach (DemoLevel level in demoLevels)
        {
            string scene = level.scene;
            if (level.button != null) level.button.onClick.AddListener(() => LoadGame(scene, true));
        }
    }

    private void Update()
    {
        if (!allowKeyboardStart) return;

        if (Input.GetKeyDown(KeyCode.Escape))
        {
            QuitGame();
            return;
        }

        if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject != null) return;
        if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space))
            StartGame();
    }

    public void StartGame() => LoadGame(firstLevelScene, false);

    private void LoadGame(string scene, bool demo)
    {
        if (loading || string.IsNullOrEmpty(scene)) return;
        loading = true;
        LevelManager.SetDemoMode(demo);
        SceneManager.LoadScene(scene);
    }

    public void QuitGame()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
