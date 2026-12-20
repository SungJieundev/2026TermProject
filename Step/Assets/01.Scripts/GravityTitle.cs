using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class GravityTitle : MonoBehaviour
{
    [SerializeField] private string firstScene = "GravityRun";
    [SerializeField] private CanvasGroup fade;
    [SerializeField] private CanvasGroup menu;
    [SerializeField] private RectTransform runner;
    [SerializeField] private RectTransform energy;
    [SerializeField] private RectTransform hangingLight;
    [SerializeField, Range(0f, 35f)] private float lampSwing = 13f;
    [SerializeField] private Image startHalo;

    private const float MenuRevealTime = 0.36f;
    private const float TransitionTime = 0.24f;

    private Vector2 menuStart;
    private float revealTime;
    private Vector2 runnerStart;
    private Vector2 energyStart;
    private Quaternion lampRestRotation;
    private float transition;
    private bool starting;

    private void Awake()
    {
        menuStart = ((RectTransform)menu.transform).anchoredPosition;
        menu.alpha = 0f;
        runnerStart = runner.anchoredPosition;
        energyStart = energy.anchoredPosition;
        lampRestRotation = hangingLight.localRotation;
        fade.alpha = 0f;
        fade.blocksRaycasts = false;
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return))
            StartGame();

        RevealMenu();
        float time = Time.unscaledTime;
        runner.anchoredPosition = runnerStart + Vector2.up * (Mathf.Sin(time * 2.1f) * 9f);
        energy.anchoredPosition = energyStart + Vector2.up * (Mathf.Sin(time * 1.5f) * 14f);
        UpdateMenuLighting(time);

        if (!starting)
            return;

        transition += Time.unscaledDeltaTime;
        fade.alpha = Mathf.Clamp01(transition / TransitionTime);
        if (transition >= TransitionTime)
        {
            enabled = false;
            SceneManager.LoadScene(firstScene);
        }
    }

    private void UpdateMenuLighting(float time)
    {
        hangingLight.localRotation =
            lampRestRotation * Quaternion.Euler(0f, 0f, Mathf.Sin(time * 1.65f) * lampSwing);

        Color haloColor = startHalo.color;
        haloColor.a = 0.34f + Mathf.Sin(time * 2.3f) * 0.10f;
        startHalo.color = haloColor;
    }

    private void RevealMenu()
    {
        if (revealTime >= MenuRevealTime)
            return;

        revealTime += Time.unscaledDeltaTime;
        float progress = Mathf.Clamp01(revealTime / MenuRevealTime);
        float remaining = 1f - progress;
        menu.alpha = 1f - remaining * remaining;
        ((RectTransform)menu.transform).anchoredPosition =
            menuStart + new Vector2(-24f, -7f) * (remaining * remaining);
    }

    public void StartGame()
    {
        if (starting)
            return;

        starting = true;
        fade.blocksRaycasts = true;
    }

    public void QuitGame()
    {
        if (!starting)
            Application.Quit();
    }
}
