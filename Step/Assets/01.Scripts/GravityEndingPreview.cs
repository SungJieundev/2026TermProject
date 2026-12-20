using UnityEngine;

public sealed class GravityEndingPreview : MonoBehaviour
{
    [Header("Final approach")]
    [SerializeField] private Transform runner;
    [SerializeField] private Transform runnerArt;
    [SerializeField] private Transform startPoint;
    [SerializeField] private Transform landingPoint;
    [SerializeField] private Transform stopPoint;
    [SerializeField] private SpriteRenderer landingRing;
    [SerializeField] private Camera stageCamera;

    [Header("Theater")]
    [SerializeField] private GravityExitLighting exitLighting;

    [Header("Clear")]
    [SerializeField] private GravityClear clearScreen;
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip landingSound;
    [SerializeField] private AudioClip finishSound;

    private const float LandingAt = 0.49f;
    private const float StopAt = 1.12f;
    private Vector3 cameraStart;
    private float cameraSize;
    private float elapsed;
    private bool landed;
    private bool opened;
    private bool finished;

    private void Start()
    {
        cameraStart = stageCamera.transform.position;
        cameraSize = stageCamera.orthographicSize;
        clearScreen.Hide();
        UpdateRunner();
        exitLighting.Apply(0f);
    }

    private void Update()
    {
        if (finished)
            return;

        elapsed += Time.unscaledDeltaTime;
        UpdateRunner();
        exitLighting.Apply(elapsed);

        if (!landed && elapsed >= LandingAt)
        {
            landed = true;
            audioSource.PlayOneShot(landingSound, 0.82f);
        }

        if (!opened && elapsed >= GravityExitLighting.DoorStartTime)
        {
            opened = true;
            audioSource.PlayOneShot(finishSound, 0.76f);
        }

        if (elapsed >= GravityExitLighting.ResultTime)
        {
            finished = true;
            clearScreen.Show();
        }
    }

    private void UpdateRunner()
    {
        float fall = Mathf.Clamp01(elapsed / LandingAt);
        float stride = Mathf.Clamp01((elapsed - LandingAt) / (StopAt - LandingAt));
        if (fall < 1f)
        {
            Vector3 position = Vector3.Lerp(startPoint.position, landingPoint.position, fall);
            position.y = Mathf.Lerp(startPoint.position.y, landingPoint.position.y, fall * fall);
            runner.position = position;
        }
        else
        {
            runner.position = Vector3.Lerp(landingPoint.position, stopPoint.position, stride);
        }

        float squash = elapsed < LandingAt ? 0f : 1f - Mathf.Clamp01((elapsed - LandingAt) / 0.15f);
        runnerArt.localRotation = Quaternion.Euler(0f, 0f, (1f - fall) * 115f);
        runnerArt.localScale = new Vector3(1f + squash * 0.19f, 1f - squash * 0.21f, 1f);
        float impact = Mathf.Clamp01((elapsed - LandingAt) / 0.34f);
        Color ring = new Color(1f, 0.76f, 0.45f, elapsed >= LandingAt ? 1f - impact : 0f);
        landingRing.color = ring;
        landingRing.transform.localScale = new Vector3(0.65f + impact * 2.8f, 0.20f + impact * 0.46f, 1f);

        float cameraPush = Ease(Mathf.Clamp01((elapsed - LandingAt) / 1.1f));
        float shake = squash * Mathf.Sin(elapsed * 110f) * 0.10f;
        stageCamera.transform.position = cameraStart + new Vector3(cameraPush * 0.72f, shake, 0f);
        stageCamera.orthographicSize = Mathf.Max(cameraSize - cameraPush * 0.27f, 8.3f / stageCamera.aspect);
    }

    private static float Ease(float progress)
    {
        return progress * progress * (3f - 2f * progress);
    }
}
