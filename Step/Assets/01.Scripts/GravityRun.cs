using UnityEngine;
using UnityEngine.UI;
using UnityEngine.SceneManagement;

public sealed class GravityRun : MonoBehaviour
{
    [System.Serializable]
    private struct TimingHint
    {
        public float fromX;
        public float toX;
        public string message;
    }

    [System.Serializable]
    private class MovingHazard
    {
        public Transform body;
        [Min(0f)] public float height = 0.9f;
        [Min(0.1f)] public float cycleSeconds = 1.3f;
        public float startOffsetSeconds;
        [System.NonSerialized] public Vector3 origin;
    }

    private const string RunControls = "Space  중력 반전     R  재시작";
    private const float CountdownBeat = 0.5f;
    private const float DeathDuration = 0.34f;

    [Header("Course")]
    [SerializeField] private Rigidbody2D player;
    [SerializeField] private Collider2D playerCollider;
    [SerializeField] private Transform startPoint;
    [SerializeField] private Transform finish;
    [SerializeField] private string nextScene;
    [SerializeField] private Collider2D[] hazards;
    [SerializeField] private MovingHazard[] movingHazards = System.Array.Empty<MovingHazard>();
    [SerializeField] private GravityTutorial tutorial;
    [SerializeField] private GravityClear finalClear;
    [SerializeField] private TimingHint[] timingHints = System.Array.Empty<TimingHint>();
    [SerializeField] private Transform rig;
    [SerializeField] private float rigSwing = 32f;

    [Header("Movement")]
    [SerializeField] private float maximumSpeed = 5.2f;
    [SerializeField] private float acceleration = 42f;
    [SerializeField] private float gravityStrength = 3.4f;
    [SerializeField] private float flipImpulse = 6.5f;
    [SerializeField] private float edgeGrace = 0.10f;
    [SerializeField] private float inputWindow = 0.14f;

    [Header("Feedback")]
    [SerializeField] private Camera stageCamera;
    [SerializeField] private Transform playerArt;
    [SerializeField] private Transform streakRoot;
    [SerializeField] private SpriteRenderer[] streaks;
    [SerializeField] private SpriteRenderer[] gravityLights;
    [SerializeField] private RectTransform progressFill;
    [SerializeField] private Image screenFlash;
    [SerializeField] private Text status;
    [SerializeField] private Text timer;
    [SerializeField] private Text countdownText;
    [SerializeField] private AudioSource audioSource;
    [SerializeField] private AudioClip countdownSound;
    [SerializeField] private AudioClip deathSound;
    [SerializeField] private AudioClip flipSound;
    [SerializeField] private AudioClip impactSound;
    [SerializeField] private AudioClip finishSound;
    [SerializeField] private AudioClip impactCrackle;
    [SerializeField] private Transform contactBurst;
    [SerializeField] private SpriteRenderer[] contactSprites;

    private static readonly Color Warm = new Color32(255, 141, 84, 255);
    private static readonly Color Cold = new Color32(89, 230, 255, 255);
    private static readonly Color DeathRed = new Color32(255, 89, 106, 255);

    private readonly ContactPoint2D[] contacts = new ContactPoint2D[8];
    private RigidbodyInterpolation2D runInterpolation;
    private Vector3 cameraCenter;
    private float launchDelay;
    private float deathDelay;
    private float clearDelay;
    private float impactPause;
    private float savedTimeScale;
    private float impactLife;
    private Color impactTint;
    private float flipBuffer;
    private float groundGrace;
    private float burst;
    private float landing;
    private float shake;
    private float flash;
    private float fallSpeed;
    private float elapsed;
    private float hazardTime;
    private float lookAhead;
    private float cameraSize;
    private int gravityDirection = -1;
    private bool groundedLastTick;
    private bool cleared;
    private bool tutorialPaused;
    private int lastCountdownNumber;
    private float tutorialTimeScale;

    private void Start()
    {
        cameraSize = stageCamera.orthographicSize;
        runInterpolation = player.interpolation;
        foreach (MovingHazard hazard in movingHazards)
            hazard.origin = hazard.body.position;
        Restart();
    }

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;
        if (Input.GetKeyDown(KeyCode.R))
            Restart();

        if (deathDelay > 0f)
        {
            // 사망 연출이 끝날 때까지 기다렸다가 시작 위치로 되돌린다.
            deathDelay = Mathf.Max(0f, deathDelay - dt);
            if (deathDelay <= 0f)
                Respawn();
            return;
        }

        if (UpdateTutorial())
            return;

        if (impactPause > 0f)
        {
            if (impactPause <= dt)
                EndImpactPause();
            else
                impactPause -= dt;
        }

        if (cleared && clearDelay > 0f)
        {
            clearDelay -= dt;
            if (clearDelay <= 0f)
                SceneManager.LoadScene(nextScene);
        }
        else if (!cleared && launchDelay > 0f)
        {
            UpdateLaunchDelay(dt);
        }
        else if (!cleared)
        {
            if (Input.GetKeyDown(KeyCode.Space))
                flipBuffer = inputWindow;
            elapsed += dt;
            status.text = GetRunHint();
        }

        timer.text = elapsed.ToString("00.00") + "초";
        float progress = Mathf.InverseLerp(startPoint.position.x, finish.position.x, player.position.x);
        progressFill.anchorMax = new Vector2(progress, 1f);
    }

    private void UpdateLaunchDelay(float dt)
    {
        int number = Mathf.Clamp(Mathf.CeilToInt(launchDelay / CountdownBeat), 1, 3);
        float beatProgress = Mathf.Clamp01(number - launchDelay / CountdownBeat);
        float punch = 1f - beatProgress;
        if (number != lastCountdownNumber)
        {
            lastCountdownNumber = number;
            countdownText.text = number.ToString();
            audioSource.PlayOneShot(countdownSound, 0.55f);
        }

        countdownText.rectTransform.localScale = Vector3.one * (1f + 0.20f * punch * punch);
        countdownText.gameObject.SetActive(true);

        launchDelay = Mathf.Max(0f, launchDelay - dt);
        if (launchDelay <= 0f)
        {
            player.interpolation = runInterpolation;
            countdownText.gameObject.SetActive(false);
            status.text = GetRunHint();
        }
    }

    private bool UpdateTutorial()
    {
        if (tutorial == null || cleared)
            return false;

        if (tutorialPaused)
        {
            // 계속하기 버튼의 클릭 요청을 받으면 일시정지를 푼다.
            if (tutorial.ContinueRequested)
                CloseTutorial();
            return true;
        }

        // 다음 안내의 표시 위치에 도달했는지 확인한다.
        if (impactPause > 0f || !tutorial.TryShowStep(player.position.x))
            return false;

        // 안내를 닫자마자 이전 Space 입력으로 반전하지 않도록 비운다.
        flipBuffer = 0f;
        tutorialTimeScale = Time.timeScale;
        Time.timeScale = 0f;
        tutorialPaused = true;
        return true;
    }

    private void CloseTutorial()
    {
        if (!tutorialPaused)
            return;

        // 안내가 열리기 전의 시간 배율로 돌아간다.
        Time.timeScale = tutorialTimeScale;
        tutorialPaused = false;
        if (tutorial != null)
            tutorial.HidePanel();
    }

    private string GetRunHint()
    {
        float x = player.position.x;
        foreach (TimingHint hint in timingHints)
        {
            if (x >= hint.fromX && x < hint.toX)
                return hint.message;
        }

        return RunControls;
    }

    private void FixedUpdate()
    {
        if (cleared || tutorialPaused || deathDelay > 0f || launchDelay > 0f || impactPause > 0f)
            return;

        MoveHazards();
        hazardTime += Time.fixedDeltaTime;
        bool fellOut = player.position.y < -2.5f || player.position.y > 8.15f;
        if (fellOut || HitHazard())
        {
            BeginDeath(fellOut);
            return;
        }

        bool grounded = IsGrounded();
        Vector2 velocity = player.velocity;
        UpdateLanding(grounded, Mathf.Abs(velocity.y));

        groundGrace = grounded ? edgeGrace : Mathf.Max(0f, groundGrace - Time.fixedDeltaTime);
        velocity.x = Mathf.MoveTowards(velocity.x, maximumSpeed, acceleration * Time.fixedDeltaTime);
        UpdateGravity(ref velocity);
        player.velocity = velocity;

        if (grounded && gravityDirection < 0)
            CheckFinish();
    }

    private void UpdateLanding(bool grounded, float verticalSpeed)
    {
        if (grounded && !groundedLastTick && fallSpeed > 4.5f)
        {
            landing = Mathf.InverseLerp(4.5f, 20f, fallSpeed);
            shake = Mathf.Max(shake, 0.22f * landing);
            audioSource.PlayOneShot(impactSound, Mathf.Lerp(0.30f, 0.76f, landing));
            audioSource.PlayOneShot(impactCrackle, landing * 0.28f);
            ShowContactBurst();
            if (landing > 0.36f)
                BeginImpactPause(0.042f);
        }
        fallSpeed = grounded ? 0f : verticalSpeed;
        groundedLastTick = grounded;
    }

    private void UpdateGravity(ref Vector2 velocity)
    {
        // Space를 누른 직후라면 발판에 닿는 순간 반전할 수 있다.
        if (flipBuffer > 0f && groundGrace > 0f)
        {
            FlipGravity(ref velocity);
            PlayFlipFeedback();
            return;
        }

        // 반전하지 않는 동안은 수직 속도를 제한하고 입력 대기 시간을 줄인다.
        velocity.y = Mathf.Clamp(velocity.y, -21f, 21f);
        flipBuffer = Mathf.Max(0f, flipBuffer - Time.fixedDeltaTime);
    }

    private void FlipGravity(ref Vector2 velocity)
    {
        // 수직 속도만 바꿔서 앞으로 달리는 속도는 유지한다.
        gravityDirection = -gravityDirection;
        player.gravityScale = -gravityDirection * gravityStrength;
        velocity.y = gravityDirection * flipImpulse;

        // 사용한 입력을 지우고 다음 착지를 기다린다.
        flipBuffer = 0f;
        groundGrace = 0f;
        groundedLastTick = false;
    }

    private void PlayFlipFeedback()
    {
        // 반전 순간에 잔광, 플래시, 화면 흔들림과 효과음을 준다.
        burst = 1f;
        flash = 0.18f;
        shake = 0.22f;
        audioSource.PlayOneShot(flipSound, 0.8f);
    }

    private void CheckFinish()
    {
        if (player.position.x >= finish.position.x)
        {
            cleared = true;
            player.velocity = Vector2.zero;
            if (finalClear != null)
            {
                timer.gameObject.SetActive(false);
                status.text = "";
                finalClear.PlayEnding(audioSource, finishSound);
                return;
            }

            flash = 0.24f;
            burst = 1f;
            audioSource.PlayOneShot(finishSound, 0.85f);
            if (string.IsNullOrEmpty(nextScene))
                status.text = "전체 구간 탈출 성공     R  다시 달리기";
            else
            {
                clearDelay = 1.2f;
                status.text = "구간 통과     다음 코스로 이동 중";
            }
        }
    }

    private bool IsGrounded()
    {
        // 플레이어 콜라이더가 닿아 있는 접촉점을 가져온다.
        int count = playerCollider.GetContacts(contacts);
        for (int i = 0; i < count; i++)
        {
            // 중력이 아래면 위쪽 법선(+Y), 위면 아래쪽 법선(-Y)을 확인한다.
            // 옆벽의 법선은 Y 성분이 작아서 착지로 처리되지 않는다.
            if (contacts[i].normal.y * -gravityDirection > 0.65f)
                return true;
        }

        return false;
    }

    private void MoveHazards()
    {
        if (movingHazards.Length == 0)
            return;

        foreach (MovingHazard hazard in movingHazards)
            hazard.body.position = GetHazardPosition(hazard);

        // 이동한 조명 위치를 바로 다음 충돌 검사에 반영한다.
        Physics2D.SyncTransforms();
    }

    private Vector3 GetHazardPosition(MovingHazard hazard)
    {
        // 조명마다 주기의 다른 지점에서 시작할 수 있다.
        float time = hazardTime + hazard.startOffsetSeconds;
        // 한 주기가 지날 때마다 각도가 한 바퀴(2π) 돈다.
        float angle = time / hazard.cycleSeconds * (2f * Mathf.PI);
        // Sin 값이 -1~1을 반복하므로 조명이 원래 위치 위아래로 움직인다.
        float heightOffset = Mathf.Sin(angle) * hazard.height;
        return hazard.origin + Vector3.up * heightOffset;
    }

    private bool HitHazard()
    {
        foreach (Collider2D hazard in hazards)
        {
            if (hazard.bounds.Intersects(playerCollider.bounds))
                return true;
        }
        return false;
    }

    private void Restart()
    {
        CloseTutorial();
        if (tutorial != null)
            tutorial.ResetSteps();
        if (finalClear != null)
            finalClear.Hide();
        timer.gameObject.SetActive(true);

        clearDelay = 0f;
        cleared = false;
        Respawn();
        flash = 0f;
    }

    private void BeginDeath(bool fellOut)
    {
        Vector2 point = player.position;
        // 충돌한 순간 움직임을 멈추고, 복귀 전에 사망 효과를 보여준다.
        deathDelay = DeathDuration;
        player.velocity = Vector2.zero;
        player.simulated = false;
        flipBuffer = groundGrace = burst = landing = 0f;
        flash = 0.24f;
        shake = 0.24f;
        audioSource.PlayOneShot(deathSound, 0.82f);

        // 화면 밖으로 떨어졌다면 화면 가장자리에서 사망 효과를 보여준다.
        if (fellOut)
        {
            float screenEdge = point.y < 0f ? 0.13f : 0.87f;
            point.y = stageCamera.ViewportToWorldPoint(new Vector3(0.5f, screenEdge, 0f)).y;
        }

        contactBurst.position = point;
        contactBurst.rotation = Quaternion.identity;
        impactTint = DeathRed;
        impactLife = 0.26f;
    }

    private void Respawn()
    {
        EndImpactPause();
        deathDelay = 0f;
        elapsed = 0f;
        hazardTime = 0f;
        // 3, 2, 1을 각각 0.5초씩 표시하고 나서 달리기를 시작한다.
        launchDelay = CountdownBeat * 3f;
        lastCountdownNumber = 0;
        countdownText.gameObject.SetActive(false);
        impactLife = 0f;
        status.text = RunControls;

        // 씬에 배치한 시작점으로 돌아가고 중력 방향을 아래로 되돌린다.
        Vector3 start = startPoint.position;
        PlacePlayerAtStart(start);
        MoveHazards();
        gravityDirection = -1;
        groundedLastTick = false;
        groundGrace = flipBuffer = burst = landing = fallSpeed = lookAhead = 0f;
        flash = 0.13f;
        shake = 0f;
        playerArt.localRotation = Quaternion.identity;
        playerArt.localScale = Vector3.one;
        cameraCenter = new Vector3(start.x + 2.6f, 2.7f, -10f);
        stageCamera.transform.position = cameraCenter;
    }

    private void PlacePlayerAtStart(Vector3 start)
    {
        player.simulated = false;
        player.interpolation = RigidbodyInterpolation2D.None;
        player.transform.position = start;
        Physics2D.SyncTransforms();

        // 중간 위치가 화면에 남지 않도록 시작점의 Transform을 물리 엔진에 먼저 동기화한다.
        player.simulated = true;
        player.position = start;
        player.velocity = Vector2.zero;
        player.gravityScale = gravityStrength;
    }

    private void LateUpdate()
    {
        if (tutorialPaused)
            return;

        float dt = Time.unscaledDeltaTime;
        if (rig != null)
            rig.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(Time.time * 2.4f) * rigSwing);

        Color mood = cleared && finalClear == null ? new Color32(111, 255, 172, 255) : gravityDirection > 0 ? Cold : Warm;
        foreach (SpriteRenderer lamp in gravityLights)
            lamp.color = Color.Lerp(lamp.color, mood, 1f - Mathf.Exp(-14f * dt));

        lookAhead = Mathf.Lerp(lookAhead, player.velocity.x * 0.27f, 1f - Mathf.Exp(-8f * dt));
        Vector3 target = new Vector3(player.transform.position.x + 2.6f + lookAhead, 2.7f, -10f);
        cameraCenter = Vector3.Lerp(cameraCenter, target, 1f - Mathf.Exp(-9f * dt));
        shake = Mathf.MoveTowards(shake, 0f, 1.5f * dt);
        float phase = Time.unscaledTime;
        stageCamera.transform.position = cameraCenter +
            new Vector3(Mathf.Sin(phase * 96f), Mathf.Sin(phase * 113f)) * shake;
        stageCamera.orthographicSize = Mathf.Max(cameraSize, 7.6f / stageCamera.aspect) + burst * 0.19f;

        float angle = gravityDirection > 0 ? 180f : 0f;
        playerArt.localRotation = Quaternion.RotateTowards(
            playerArt.localRotation, Quaternion.Euler(0f, 0f, angle), 1550f * dt);
        playerArt.localScale = new Vector3(1f + landing * 0.18f - burst * 0.12f,
            1f - landing * 0.22f + burst * 0.26f, 1f);
        if (deathDelay > 0f)
        {
            float remaining = deathDelay / DeathDuration;
            playerArt.localScale = Vector3.one * (remaining * remaining);
        }

        streakRoot.localRotation = Quaternion.Euler(0f, 0f, angle);
        streakRoot.localScale = new Vector3(1f + (1f - burst) * 0.7f, 0.65f + (1f - burst) * 0.9f, 1f);
        foreach (SpriteRenderer streak in streaks)
        {
            Color streakColor = mood;
            streakColor.a = burst * burst * 0.86f;
            streak.color = streakColor;
        }
        impactLife = Mathf.Max(0f, impactLife - dt);
        float impactProgress = 1f - impactLife / 0.26f;
        contactBurst.localScale = Vector3.one * Mathf.Lerp(0.62f, 1.68f, impactProgress);
        Color impactColor = impactTint;
        impactColor.a = (1f - impactProgress) * (1f - impactProgress);
        foreach (SpriteRenderer sprite in contactSprites)
            sprite.color = impactColor;

        Color flashColor = deathDelay > 0f ? DeathRed : mood;
        flashColor.a = flash;
        screenFlash.color = flashColor;
        burst = Mathf.MoveTowards(burst, 0f, 4.8f * dt);
        landing = Mathf.MoveTowards(landing, 0f, 7f * dt);
        flash = Mathf.MoveTowards(flash, 0f, 2.9f * dt);
    }
    private void ShowContactBurst()
    {
        Vector2 contactPoint = player.position + Vector2.up * (gravityDirection * playerCollider.bounds.extents.y);
        contactBurst.position = contactPoint;
        contactBurst.rotation = Quaternion.Euler(0f, 0f, gravityDirection > 0 ? 180f : 0f);
        impactTint = gravityDirection > 0 ? Cold : Warm;
        impactLife = 0.26f;
    }

    private void BeginImpactPause(float duration)
    {
        savedTimeScale = Time.timeScale;
        impactPause = duration;
        Time.timeScale = savedTimeScale * 0.12f;
    }

    private void EndImpactPause()
    {
        if (impactPause != 0f)
        {
            Time.timeScale = savedTimeScale;
            impactPause = 0f;
        }
    }

    private void OnDisable()
    {
        CloseTutorial();
        EndImpactPause();
    }
}
