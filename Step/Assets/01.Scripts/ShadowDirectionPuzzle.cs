using System;
using UnityEngine;

public sealed class ShadowDirectionPuzzle : MonoBehaviour
{
    [Serializable]
    private sealed class Spotlight
    {
        [SerializeField] private Transform console;
        [SerializeField] private SpriteRenderer indicator;
        [SerializeField] private Color activeColor;
        [SerializeField] private Transform fixture;
        [SerializeField] private Transform beam;
        [SerializeField] private Transform shadowPlatform;
        [SerializeField, Min(0.1f)] private float projectionDistance = 2.5f;
        [SerializeField, Range(8f, 172f)] private float startingAngle = 90f;

        public float Angle { get; private set; }
        public bool IsOn => beam.gameObject.activeSelf;

        public bool IsNear(Vector2 point)
        {
            Vector2 offset = point - (Vector2)console.position;
            return Mathf.Abs(offset.x) <= 0.95f && Mathf.Abs(offset.y) <= 0.28f;
        }

        public void ResetAim()
        {
            ApplyAngle(startingAngle);
            beam.gameObject.SetActive(false);
            shadowPlatform.gameObject.SetActive(false);
            indicator.color = Color.Lerp(Color.black, activeColor, 0.45f);
        }

        public void Turn(float delta)
        {
            ApplyAngle(Mathf.Clamp(Angle + delta, 8f, 172f));
            beam.gameObject.SetActive(true);
            shadowPlatform.gameObject.SetActive(true);
            indicator.color = activeColor;
        }

        private void ApplyAngle(float angle)
        {
            Angle = angle;
            float radians = angle * Mathf.Deg2Rad;
            Vector3 direction = new Vector3(Mathf.Cos(radians), Mathf.Sin(radians), 0f);
            Vector3 origin = fixture.position;
            fixture.rotation = Quaternion.Euler(0f, 0f, angle);
            shadowPlatform.position = origin + direction * projectionDistance;

            // The beam sprite radiates from its lower-left corner and widens toward the right edge.
            Vector3 beamSize = beam.lossyScale;
            float spriteDirection = Mathf.Atan2(beamSize.y * 0.62f, beamSize.x) * Mathf.Rad2Deg;
            Quaternion rotation = Quaternion.Euler(0f, 0f, angle - spriteDirection);
            beam.SetPositionAndRotation(
                origin + rotation * new Vector3(beamSize.x * 0.5f, beamSize.y * 0.5f, 0f), rotation);
        }
    }

    [SerializeField] private Spotlight lowerLight;
    [SerializeField] private Spotlight upperLight;
    [SerializeField, Min(1f)] private float turnSpeed = 62f;

    public void ResetPuzzle()
    {
        lowerLight.ResetAim();
        upperLight.ResetAim();
    }

    public string HandleInput(Vector2 playerPosition, bool grounded)
    {
        Spotlight light = null;
        if (grounded)
        {
            if (lowerLight.IsNear(playerPosition))
                light = lowerLight;
            else if (upperLight.IsNear(playerPosition))
                light = upperLight;
        }

        if (light != null)
        {
            int turn = (Input.GetKey(KeyCode.Q) ? 1 : 0) - (Input.GetKey(KeyCode.E) ? 1 : 0);
            if (turn != 0)
                light.Turn(turn * turnSpeed * Time.deltaTime);

            return light.IsOn
                ? $"{Mathf.RoundToInt(light.Angle)}°   |   Q / E 길게 눌러 조명 돌리기"
                : "Q / E를 길게 눌러 조명을 켜고 돌리세요";
        }

        if (upperLight.IsOn)
            return "그림자에서 비상구까지 점프가 닿는지 살펴보세요";

        return lowerLight.IsOn
            ? "그림자를 맞춰 위쪽 콘솔에 올라가세요"
            : "무대 아래 조명 콘솔을 조사하세요";
    }
}
