using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class GravityClear : MonoBehaviour
{
    [SerializeField] private GameObject panel;
    [SerializeField] private RectTransform card;
    [SerializeField] private RectTransform confettiArea;
    [SerializeField] private RectTransform[] confetti = System.Array.Empty<RectTransform>();
    [SerializeField] private GravityExitLighting exitLighting;
    [SerializeField] private string replayScene = "GravityRun";
    [SerializeField] private string titleScene = "GravityTitle";

    private const float ConfettiTime = 3.2f;
    private float animationTime;
    private bool showing;
    private bool playingEnding;
    private float endingTime;
    private AudioSource endingAudio;
    private AudioClip endingSound;

    public void PlayEnding(AudioSource source, AudioClip sound)
    {
        if (exitLighting == null)
        {
            source.PlayOneShot(sound, 0.85f);
            Show();
            return;
        }

        endingAudio = source;
        endingSound = sound;
        endingTime = 0f;
        playingEnding = true;
        exitLighting.Apply(0f);
    }

    public void Show()
    {
        animationTime = 0f;
        showing = true;
        card.localScale = Vector3.one * 0.82f;
        panel.SetActive(true);
        UpdateConfetti();
    }

    public void Hide()
    {
        showing = false;
        playingEnding = false;
        panel.SetActive(false);
        if (exitLighting != null)
            exitLighting.Apply(0f);
    }

    private void Update()
    {
        if (playingEnding)
        {
            UpdateEnding();
            return;
        }

        if (!showing || animationTime >= ConfettiTime)
            return;

        animationTime += Time.unscaledDeltaTime;
        float remaining = 1f - Mathf.Clamp01(animationTime / 0.32f);
        card.localScale = Vector3.one * (1f - 0.18f * remaining * remaining * remaining);
        UpdateConfetti();
    }

    private void UpdateEnding()
    {
        float before = endingTime;
        endingTime += Time.unscaledDeltaTime;
        exitLighting.Apply(endingTime);

        if (before < GravityExitLighting.DoorStartTime && endingTime >= GravityExitLighting.DoorStartTime)
            endingAudio.PlayOneShot(endingSound, 0.85f);

        // 조명과 문 열림이 끝난 뒤 컨페티와 결과 패널을 함께 띄운다.
        if (endingTime >= GravityExitLighting.ResultTime)
        {
            playingEnding = false;
            Show();
        }
    }

    private void UpdateConfetti()
    {
        if (confetti.Length == 0)
            return;

        Rect area = confettiArea.rect;
        for (int i = 0; i < confetti.Length; i++)
        {
            RectTransform piece = confetti[i];
            float time = animationTime - (i % 9) * 0.023f;
            piece.gameObject.SetActive(time >= 0f && animationTime < ConfettiTime);
            if (!piece.gameObject.activeSelf)
                continue;

            float side = i % 2 == 0 ? -1f : 1f;
            float drift = 195f + (i * 29 % 240);
            float lift = 380f + (i * 37 % 510);
            float x = side * (area.width * 0.43f - drift * time) +
                Mathf.Sin(time * (4f + i % 3) + i) * 23f * time;
            float y = -area.height * 0.39f + lift * time - 265f * time * time;
            piece.anchoredPosition = new Vector2(x, y);
            piece.localRotation = Quaternion.Euler(0f, 0f, i * 31f + time * side * (148f + i % 7 * 21f));
            piece.localScale = new Vector3(0.38f + 0.62f * Mathf.Abs(Mathf.Cos(time * 6f + i)), 1f, 1f);
        }
    }

    public void Replay()
    {
        SceneManager.LoadScene(replayScene);
    }

    public void GoToTitle()
    {
        SceneManager.LoadScene(titleScene);
    }
}
