using UnityEngine;

public sealed class GravityExitLighting : MonoBehaviour
{
    public const float DoorStartTime = 1.25f;
    public const float ResultTime = 2.18f;

    [SerializeField] private SpriteRenderer[] warningLights;
    [SerializeField] private SpriteRenderer[] houseLights;
    [SerializeField] private SpriteRenderer spotlight;
    [SerializeField] private Transform doorLeft;
    [SerializeField] private Transform doorRight;
    [SerializeField] private float slideDistance = 0.57f;
    [SerializeField] private float lightStagger = 0.08f;

    private Vector3 leftDoorStart;
    private Vector3 rightDoorStart;

    private void Awake()
    {
        leftDoorStart = doorLeft.localPosition;
        rightDoorStart = doorRight.localPosition;
        Apply(0f);
    }

    public void Apply(float elapsed)
    {
        float warningFade = Fade(elapsed, 0.70f, 0.35f);
        foreach (SpriteRenderer light in warningLights)
            SetAlpha(light, 0.95f * (1f - warningFade));

        for (int i = 0; i < houseLights.Length; i++)
            SetAlpha(houseLights[i], 0.84f * Fade(elapsed, 0.83f + i * lightStagger, 0.36f));

        SetAlpha(spotlight, 0.68f * Fade(elapsed, 1.08f, 0.47f));

        float doorOpening = Fade(elapsed, DoorStartTime, 0.57f);
        doorLeft.localPosition = leftDoorStart + Vector3.left * (doorOpening * slideDistance);
        doorRight.localPosition = rightDoorStart + Vector3.right * (doorOpening * slideDistance);
    }

    private static void SetAlpha(SpriteRenderer sprite, float alpha)
    {
        Color tint = sprite.color;
        tint.a = alpha;
        sprite.color = tint;
    }

    private static float Fade(float elapsed, float start, float duration)
    {
        float progress = Mathf.Clamp01((elapsed - start) / duration);
        return progress * progress * (3f - 2f * progress);
    }
}
