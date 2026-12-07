using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;
using TMPro;

public class GameOverManager : MonoBehaviour
{
    [Header("UI")]
    [SerializeField] private GameObject gameOverPanel;
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text reasonText;
    [SerializeField] private Button restartButton;
    [SerializeField] private Button mainMenuButton;

    [Header("Scenes")]
    [Tooltip("The exact name of the main menu scene.")]
    [SerializeField] private string mainMenuSceneName = "MainMenu";

    [Header("References (found automatically if left empty)")]
    [SerializeField] private EnemyGeneral enemyGeneral;

    [Header("Settings")]
    [SerializeField] private float checkInterval = 0.5f;

    private bool gameEnded;
    private bool hadObjectives;
    private bool hadPlayerUnits;
    private float checkTimer;

    private void Awake()
    {
        Time.timeScale = 1f;

        if (enemyGeneral == null)
            enemyGeneral = FindAnyObjectByType<EnemyGeneral>();

        if (gameOverPanel != null)
            gameOverPanel.SetActive(false);

        if (restartButton != null)
            restartButton.onClick.AddListener(Restart);

        if (mainMenuButton != null)
            mainMenuButton.onClick.AddListener(GoToMainMenu);
    }

    private void Start()
    {
        hadObjectives = BaseBuilding.AnyAlive();
        hadPlayerUnits = AnyPlayerUnitAlive();

        if (!hadObjectives)
            Debug.LogWarning("GameOverManager: no objective buildings found, so losing them will not end the game.");

        if (!hadPlayerUnits)
            Debug.LogWarning("GameOverManager: no player units found, so losing them will not end the game.");

        if (enemyGeneral == null)
            Debug.LogWarning("GameOverManager: no EnemyGeneral found, so victory is not possible.");
    }

    private void OnDestroy()
    {
        Time.timeScale = 1f;
    }

    private void Update()
    {
        if (gameEnded)
            return;

        checkTimer -= Time.unscaledDeltaTime;

        if (checkTimer > 0f)
            return;

        checkTimer = checkInterval;

        bool buildingsAlive = BaseBuilding.AnyAlive();
        bool playersAlive = AnyPlayerUnitAlive();

        if (hadObjectives && !buildingsAlive)
        {
            EndGame("Defeat", "All of your buildings were destroyed.");
            return;
        }

        if (hadPlayerUnits && !playersAlive)
        {
            EndGame("Defeat", "All of your units were defeated.");
            return;
        }

        if (enemyGeneral != null &&
            enemyGeneral.IsFinished &&
            buildingsAlive &&
            playersAlive)
        {
            EndGame("Victory", "Every enemy was defeated.");
        }
    }

    private bool AnyPlayerUnitAlive()
    {
        UnitFaction[] units = FindObjectsByType<UnitFaction>();

        foreach (UnitFaction unit in units)
        {
            if (unit == null || unit.Team != UnitFaction.Faction.Player)
                continue;

            UnitCombatStats stats = unit.GetComponent<UnitCombatStats>();

            if (stats != null && !stats.IsDead)
                return true;
        }

        return false;
    }

    private void EndGame(string title, string reason)
    {
        gameEnded = true;
        Time.timeScale = 0f;

        if (enemyGeneral != null && enemyGeneral.WaveNumber > 0)
        {
            if (title == "Victory")
                reason += "\nYou held out through " + enemyGeneral.TotalWaves + " waves.";
            else
                reason += "\nYou reached wave " + enemyGeneral.WaveNumber + ".";
        }

        if (titleText != null)
            titleText.text = title;

        if (reasonText != null)
            reasonText.text = reason;

        if (gameOverPanel != null)
            gameOverPanel.SetActive(true);

        Debug.Log(title + ": " + reason);
    }

    private void Restart()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    private void GoToMainMenu()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(mainMenuSceneName);
    }
}