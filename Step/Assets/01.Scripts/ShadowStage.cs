using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

public sealed class ShadowStage : MonoBehaviour
{
    [SerializeField] private Rigidbody2D player;
    [SerializeField] private Collider2D playerCollider;
    [SerializeField] private Transform spawn;
    [SerializeField] private Transform switchPosition;
    [SerializeField] private Transform exitPosition;
    [SerializeField] private Transform upperSwitchPosition;
    [SerializeField] private SpriteRenderer spotlightBeam;
    [SerializeField] private SpriteRenderer upperBeam;
    [SerializeField] private GameObject upperShadowPlatform;
    [SerializeField] private SpriteRenderer upperSwitchIndicator;
    [SerializeField] private GameObject shadowPlatform;
    [SerializeField] private SpriteRenderer switchIndicator;
    [SerializeField] private SpriteRenderer exitIndicator;
    [SerializeField] private Text status;

    [Header("Room progression")]
    [SerializeField] private string nextScene;
    [SerializeField] private ShadowDirectionPuzzle directionPuzzle;

    [Header("Movement")]
    [SerializeField] private float moveSpeed = 5.2f;
    [SerializeField] private float jumpSpeed = 10.5f;
    [SerializeField] private float switchRadius = 1.2f;

    private static readonly Color32 Amber = new Color32(255, 192, 111, 255);
    private static readonly Color32 Unlit = new Color32(120, 69, 91, 255);
    private static readonly Color32 Cleared = new Color32(176, 255, 207, 255);
    private readonly ContactPoint2D[] contacts = new ContactPoint2D[8];
    private float movement;
    private float jumpBuffer;
    private float groundGrace;
    private enum Lighting { Off, Amber, Blue }
    private static readonly Color32 Blue = new Color32(120, 223, 255, 255);
    private Lighting lighting;
    private float spotlightAlpha;
    private float upperAlpha;
    private bool cleared;

    private void Start()
    {
        if (directionPuzzle != null)
        {
            ResetRoom();
            return;
        }

        spotlightAlpha = spotlightBeam.color.a;
        upperAlpha = upperBeam.color.a;
        ResetRoom();
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.R))
            ResetRoom();

        if (cleared)
        {
            if (!string.IsNullOrEmpty(nextScene) && Input.GetKeyDown(KeyCode.E))
                SceneManager.LoadScene(nextScene);
            return;
        }

        movement = (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow) ? 1 : 0)
            - (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow) ? 1 : 0);
        if (Input.GetKeyDown(KeyCode.Space))
            jumpBuffer = 0.12f;

        bool routeComplete;
        if (directionPuzzle != null)
        {
            status.text = directionPuzzle.HandleInput(player.position, IsGrounded());
            routeComplete = true;
        }
        else
        {
            UpdateTutorialLighting();
            routeComplete = lighting == Lighting.Blue;
        }

        Vector2 exitOffset = player.position - (Vector2)exitPosition.position;
        if (routeComplete && Mathf.Abs(exitOffset.x) < 0.46f && Mathf.Abs(exitOffset.y) < 0.22f && IsGrounded())
        {
            cleared = true;
            exitIndicator.color = Cleared;
            player.velocity = Vector2.zero;
            status.text = string.IsNullOrEmpty(nextScene) ? "탈출 성공" : "탈출 성공   |   E   다음 방";
        }
    }

    private void UpdateTutorialLighting()
    {
        bool nearSwitch = Vector2.Distance(player.position, switchPosition.position) <= switchRadius;
        Vector2 upperOffset = player.position - (Vector2)upperSwitchPosition.position;
        bool nearUpperSwitch = Mathf.Abs(upperOffset.x) <= 0.65f &&
            Mathf.Abs(upperOffset.y) <= 0.22f && IsGrounded();
        if (Input.GetKeyDown(KeyCode.E))
        {
            if (nearUpperSwitch && lighting != Lighting.Off)
                SetLight(lighting == Lighting.Blue ? Lighting.Amber : Lighting.Blue);
            else if (nearSwitch)
                SetLight(lighting == Lighting.Amber ? Lighting.Off : Lighting.Amber);
        }

        if (nearUpperSwitch && lighting != Lighting.Off)
            status.text = lighting == Lighting.Blue ? "E   주황 조명으로 전환" : "E   파란 조명으로 전환";
        else if (nearSwitch)
            status.text = lighting == Lighting.Amber ? "E   주황 조명 끄기" : "E   주황 조명 켜기";
        else
            status.text = lighting switch
            {
                Lighting.Amber => "첫 그림자를 밟고 위쪽 스위치로 가세요",
                Lighting.Blue => "파란 그림자를 밟고 비상구로 가세요",
                _ => "무대 조명 스위치에 다가가세요"
            };
    }

    private void FixedUpdate()
    {
        if (cleared)
            return;

        if (player.position.y < -2f)
        {
            ResetRoom();
            return;
        }

        groundGrace = IsGrounded() && player.velocity.y <= 0.05f
            ? 0.09f : Mathf.Max(0f, groundGrace - Time.fixedDeltaTime);

        Vector2 velocity = player.velocity;
        velocity.x = movement * moveSpeed;
        if (jumpBuffer > 0f && groundGrace > 0f)
        {
            velocity.y = jumpSpeed;
            jumpBuffer = 0f;
            groundGrace = 0f;
        }

        player.velocity = velocity;
        jumpBuffer = Mathf.Max(0f, jumpBuffer - Time.fixedDeltaTime);
    }

    private bool IsGrounded()
    {
        int count = playerCollider.GetContacts(contacts);
        for (int i = 0; i < count; i++)
        {
            if (contacts[i].normal.y > 0.6f)
                return true;
        }

        return false;
    }

    private void ResetRoom()
    {
        cleared = false;
        movement = jumpBuffer = groundGrace = 0f;
        player.position = spawn.position;
        player.velocity = Vector2.zero;
        exitIndicator.color = Amber;
        if (directionPuzzle != null)
        {
            directionPuzzle.ResetPuzzle();
            status.text = "무대 아래 조명 콘솔을 조사하세요";
            return;
        }

        SetLight(Lighting.Off);
        FadeBeam(spotlightBeam, 0f, 1f);
        FadeBeam(upperBeam, 0f, 1f);
        status.text = "무대 조명 스위치에 다가가세요";
    }

    private void SetLight(Lighting next)
    {
        lighting = next;
        shadowPlatform.SetActive(next == Lighting.Amber);
        upperShadowPlatform.SetActive(next == Lighting.Blue);
        switchIndicator.color = next == Lighting.Amber ? Amber : Unlit;
        upperSwitchIndicator.color = next == Lighting.Blue ? Blue : new Color32(64, 106, 135, 255);
    }

    private void LateUpdate()
    {
        if (directionPuzzle != null)
            return;

        float fadeStep = 2.4f * Time.deltaTime;
        FadeBeam(spotlightBeam, lighting == Lighting.Amber ? spotlightAlpha : 0f, fadeStep);
        FadeBeam(upperBeam, lighting == Lighting.Blue ? upperAlpha : 0f, fadeStep);
    }

    private static void FadeBeam(SpriteRenderer beam, float targetAlpha, float step)
    {
        Color color = beam.color;
        color.a = Mathf.MoveTowards(color.a, targetAlpha, step);
        beam.color = color;
        beam.gameObject.SetActive(color.a > 0f);
    }
}
