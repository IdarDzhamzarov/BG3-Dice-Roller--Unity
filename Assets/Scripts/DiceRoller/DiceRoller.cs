using UnityEngine;
using Utilities;
using Random = UnityEngine.Random;
using DG.Tweening;
using System.Collections;

[RequireComponent(typeof(DiceSides))]
[RequireComponent(typeof(Rigidbody))]
[RequireComponent(typeof(Collider))]
[RequireComponent(typeof(AudioSource))]
public class DiceRoller : MonoBehaviour
{
    [Header("===Dice Settings ===")]
    [SerializeField][Range(1f, 20f)] float rollForce = 8f;
    [SerializeField][Range(0.5f, 5f)] float rollHeight = 2.5f;
    [SerializeField][Range(0.5f, 10f)] float spinForce = 3f;
    [SerializeField][Range(1f, 10f)] float maxRollTime = 4f;
    [SerializeField][Range(0.01f, 1f)] float minAngularVelocity = 0.3f;
    [SerializeField][Range(0.1f, 2f)] float stopThreshold = 0.5f;

    [Header("=== Roll Animation ===")]
    [SerializeField] Transform[] trajectoryPoints;
    [SerializeField][Range(0.5f, 3f)] float flightDuration = 1.5f;
    [SerializeField] AnimationCurve heightCurve = AnimationCurve.EaseInOut(0, 0, 1, 0);
    [SerializeField] AnimationCurve speedCurve = AnimationCurve.Linear(0, 0, 1, 1);
    [SerializeField] Vector3 spinRotations = new Vector3(3, 1, 2);
    [SerializeField][Range(0.1f, 0.95f)] float physicsBlendStart = 0.7f;
    [SerializeField] float landingHeight = 0.1f;

    [Header("=== Bounce Physics ===")]
    [SerializeField][Range(0.1f, 0.95f)] float bounceDamping = 0.65f;
    [SerializeField][Range(0.1f, 0.95f)] float groundBounceDamping = 0.55f;
    [SerializeField][Range(0.1f, 0.95f)] float angularBounceDamping = 0.7f;
    [SerializeField][Range(0.01f, 1f)] float minBounceHeight = 0.2f;
    [SerializeField][Range(0.1f, 5f)] float frictionDrag = 1.2f;
    [SerializeField][Range(0.01f, 1f)] float angularDrag = 0.3f;
    [SerializeField][Range(1f, 5f)] float gravityScale = 2.5f;

    [Header("=== Pre-Roll Effects ===")]
    [SerializeField] GameObject chargeGlowEffect;
    [SerializeField] GameObject chargeParticles;
    [SerializeField] LineRenderer trajectoryLine;
    [SerializeField][Range(0.3f, 2f)] float chargeDuration = 0.8f;
    [SerializeField] Color chargeColor = new Color(1f, 0.8f, 0.2f, 0.7f);
    [SerializeField] AudioClip chargeSound;

    [Header("=== UI References ===")]
    [SerializeField] TMPro.TextMeshProUGUI resultText;
    [SerializeField] TMPro.TextMeshProUGUI rollNumberText;
    [SerializeField] GameObject diceHighlight;
    [SerializeField] CanvasGroup resultCanvasGroup;
    [SerializeField] RectTransform resultIcon;

    [Header("=== Check System ===")]
    [SerializeField] private int difficultyClass = 10;
    [SerializeField] private int modifier = 0;
    [SerializeField] private bool randomizeDC = false;
    [SerializeField] private TMPro.TextMeshProUGUI dcText;
    [SerializeField] private TMPro.TextMeshProUGUI modifierText;
    [SerializeField] private GameObject successParticles;
    [SerializeField] private GameObject failureParticles;

    [Header("=== Audio ===")]
    [SerializeField] AudioClip rollStartClip;
    [SerializeField] AudioClip rollLoopClip;
    [SerializeField] AudioClip[] impactClips;
    [SerializeField] AudioClip[] bounceClips;
    [SerializeField] AudioClip slideClip;
    [SerializeField] AudioClip resultRevealClip;
    [SerializeField][Range(0.5f, 2f)] float minPitch = 0.9f;
    [SerializeField][Range(0.5f, 2f)] float maxPitch = 1.2f;

    [Header("=== Visual Effects ===")]
    [SerializeField] GameObject dustEffect;
    [SerializeField] GameObject sparkleEffect;
    [SerializeField] GameObject shadowProjector;
    [SerializeField][Range(0.1f, 2f)] float dustScale = 0.5f;

    [Header("=== Debug ===")]
    [SerializeField] bool showTrajectoryGizmos = true;
    [SerializeField] Color trajectoryColor = Color.yellow;
    [SerializeField] bool showDebugLogs = false;

    /// <summary>
    /// Событие вызывается после завершения броска для не-критических результатов.
    /// Параметры: выпавшее число, является ли результат критическим.
    /// Используется для активации кнопки модификатора.
    /// </summary>
    public event System.Action<int, bool> OnRollCompleted;

    private DiceSides diceSides;
    private AudioSource audioSource;
    private Rigidbody rb;
    private Collider diceCollider;

    private CountdownTimer rollTimer;
    private CountdownTimer slideTimer;

    private Vector3 originPosition;
    private Vector3 targetPosition;
    private Vector3 slideVelocity;
    private Vector3[] calculatedPath;

    private bool isSliding;
    private bool isRolling;
    private bool isFlying;
    private bool isCharging;
    private bool hasLanded;
    private float flightProgress;
    private int collisionCount;

    private Tween resultScaleTween;
    private Tween resultFadeTween;
    private Tween glowPulseTween;
    private Tween chargeScaleTween;
    private Tween chargeRotateTween;
    private Tween numberScaleTween;
    private Material glowMaterial;

    private GameObject currentGlow;
    private GameObject currentParticles;

    private int lastRollResult;

    private void Awake()
    {
        diceSides = GetComponent<DiceSides>();
        audioSource = GetComponent<AudioSource>();
        rb = GetComponent<Rigidbody>();
        diceCollider = GetComponent<Collider>();

        // Настройка физики для реалистичного поведения кубика
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        rb.maxAngularVelocity = 50f;
        rb.mass = 0.5f;
        rb.linearDamping = 0.1f;
        rb.angularDamping = 0.05f;

        // Увеличенная гравитация для более быстрого падения
        Physics.gravity = new Vector3(0, -9.81f * gravityScale, 0);

        resultText.text = "";
        if (rollNumberText) rollNumberText.text = "";
        originPosition = transform.position;
        targetPosition = originPosition;

        // Таймер автоматической остановки, если кубик долго не останавливается
        rollTimer = new CountdownTimer(maxRollTime);
        rollTimer.OnTimerStop += () => {
            if (!isSliding) StartSlide();
        };

        // Таймер финального скольжения перед определением результата
        slideTimer = new CountdownTimer(0.3f);
        slideTimer.OnTimerStop += FinalizeRoll;

        InitializeEffects();

        if (diceHighlight) diceHighlight.SetActive(false);
        if (shadowProjector) shadowProjector.SetActive(false);
        if (resultCanvasGroup)
        {
            resultCanvasGroup.alpha = 0f;
            resultCanvasGroup.gameObject.SetActive(false);
        }
        if (trajectoryLine) trajectoryLine.gameObject.SetActive(false);

        UpdateCheckUITexts();
    }

    private void UpdateCheckUITexts()
    {
        if (dcText) dcText.text = $"{difficultyClass}";
        if (modifierText) modifierText.text = $"Mod: {(modifier >= 0 ? "+" : "")}{modifier}";
    }

    private void InitializeEffects()
    {
        // Создание и настройка эффекта зарядки (свечение вокруг кубика)
        if (chargeGlowEffect)
        {
            currentGlow = Instantiate(chargeGlowEffect, transform);
            currentGlow.transform.localPosition = Vector3.zero;
            currentGlow.SetActive(false);

            var renderer = currentGlow.GetComponent<Renderer>();
            if (renderer)
            {
                glowMaterial = renderer.material;
                if (glowMaterial)
                {
                    glowMaterial.SetColor("_Color", chargeColor);
                    glowMaterial.SetFloat("_Alpha", 0f);
                }
            }
        }

        // Создание партиклов зарядки
        if (chargeParticles)
        {
            currentParticles = Instantiate(chargeParticles, transform);
            currentParticles.transform.localPosition = Vector3.zero;
            currentParticles.SetActive(false);
        }
    }

    private void OnMouseUp()
    {
        if (rollTimer.IsRunning || isCharging || isRolling) return;
        StartRollSequence();
    }

    private void Update()
    {
        rollTimer.Tick(Time.deltaTime);
        slideTimer.Tick(Time.deltaTime);

        if (isSliding) UpdateSlide();
        if (shadowProjector) UpdateShadow();

        // Проверка на остановку кубика: скорость и угловая скорость ниже порога
        if (isRolling && !isSliding && !isFlying)
        {
            float speed = rb.linearVelocity.magnitude;
            float angularSpeed = rb.angularVelocity.magnitude;

            if (speed < stopThreshold && angularSpeed < minAngularVelocity && hasLanded)
            {
                if (!isSliding) StartSlide();
            }
        }
    }

    private void FixedUpdate()
    {
        // Динамическое трение: чем дольше катится, тем сильнее замедляется
        if (isRolling && !isSliding && !isFlying)
        {
            if (hasLanded)
            {
                float frictionMultiplier = 1 + (1 - rollTimer.Progress) * 2f;
                rb.linearDamping = 0.1f * frictionMultiplier * frictionDrag;
                rb.angularDamping = 0.05f * frictionMultiplier * angularDrag;
            }
        }
    }

    private void OnCollisionEnter(Collision col)
    {
        collisionCount++;

        if (isFlying)
        {
            if (flightProgress > physicsBlendStart)
            {
                SpawnDustEffect(col);
                PlayImpactSound(col);
            }
            return;
        }

        if (isRolling && !isSliding) HandleBounce(col);

        PlayImpactSound(col);
        SpawnDustEffect(col);

        if (isRolling && rb.angularVelocity.magnitude < minAngularVelocity * 0.5f && hasLanded)
        {
            StartSlide();
        }
    }

    private void OnCollisionStay(Collision col)
    {
        if (isRolling && !isSliding && !isFlying && hasLanded)
        {
            // Постоянное замедление при контакте с поверхностью
            rb.linearVelocity *= (1 - Time.deltaTime * 1.5f);
        }
    }

    private void OnCollisionExit(Collision col)
    {
        if (collisionCount > 0) collisionCount--;
    }

    #region Roll Sequence

    private void StartRollSequence() => StartCoroutine(ChargeSequence());

    /// <summary>
    /// Этап зарядки перед броском: анимация кубика, свечение, партиклы.
    /// Создаёт эффект "накопления энергии" перед броском.
    /// </summary>
    private IEnumerator ChargeSequence()
    {
        isCharging = true;

        // Активация свечения с пульсирующей анимацией
        if (currentGlow)
        {
            currentGlow.SetActive(true);
            glowPulseTween?.Kill();
            glowPulseTween = currentGlow.transform
                .DOScale(1.2f, chargeDuration / 2f)
                .SetEase(Ease.InOutSine)
                .SetLoops(-1, LoopType.Yoyo);

            if (glowMaterial)
            {
                DOVirtual.Float(0f, 1f, chargeDuration / 2f, (value) => {
                    glowMaterial.SetFloat("_Alpha", value);
                }).SetEase(Ease.InOutSine);
            }
        }

        // Вращающиеся партиклы вокруг кубика
        if (currentParticles)
        {
            currentParticles.SetActive(true);
            currentParticles.transform.DORotate(
                new Vector3(0, 360, 0),
                chargeDuration,
                RotateMode.LocalAxisAdd
            ).SetEase(Ease.Linear);
        }

        // Анимация "надувания" кубика: увеличение и возврат к размеру
        Vector3 originalScale = transform.localScale;
        chargeScaleTween?.Kill();
        chargeScaleTween = transform
            .DOScale(originalScale * 1.15f, chargeDuration / 4f)
            .SetEase(Ease.InOutSine)
            .SetLoops(2, LoopType.Yoyo)
            .OnComplete(() => {
                transform.DOScale(originalScale, 0.2f).SetEase(Ease.InBack);
            });

        // Легкое покачивание кубика во время зарядки
        chargeRotateTween?.Kill();
        chargeRotateTween = transform
            .DORotate(new Vector3(0, 15, 0), chargeDuration / 4f, RotateMode.LocalAxisAdd)
            .SetEase(Ease.InOutSine)
            .SetLoops(2, LoopType.Yoyo);

        if (trajectoryLine) ShowTrajectory();
        if (chargeSound) audioSource.PlayOneShot(chargeSound, 0.5f);

        yield return new WaitForSeconds(chargeDuration);

        yield return StartCoroutine(PreRollFinalEffect());

        StartAnimatedRoll();
        isCharging = false;
    }

    /// <summary>
    /// Финальный эффект перед броском: вспышка, рывок вверх, взрыв партиклов.
    /// Создаёт момент "высвобождения" энергии.
    /// </summary>
    private IEnumerator PreRollFinalEffect()
    {
        // Вспышка света
        if (glowMaterial)
        {
            DOVirtual.Float(1f, 2f, 0.3f, (value) => {
                glowMaterial.SetFloat("_Alpha", value);
                glowMaterial.SetColor("_Color", Color.white);
            });
        }

        // Рывок вверх перед полётом
        transform.DOJump(
            transform.position + Vector3.up * 0.3f,
            0.2f,
            1,
            0.3f
        );

        audioSource.PlayOneShot(rollStartClip, 0.8f);

        // Взрыв партиклов
        if (currentParticles)
        {
            var ps = currentParticles.GetComponent<ParticleSystem>();
            if (ps)
            {
                var burst = ps.emission;
                burst.SetBurst(0, new ParticleSystem.Burst(0f, 30));
                ps.Play();
            }
        }

        yield return new WaitForSeconds(0.3f);

        // Отключение эффектов
        if (currentGlow) currentGlow.SetActive(false);
        if (currentParticles) currentParticles.SetActive(false);
        if (trajectoryLine) trajectoryLine.gameObject.SetActive(false);

        glowPulseTween?.Kill();
        chargeScaleTween?.Kill();
        chargeRotateTween?.Kill();
    }

    #endregion

    #region Animated Roll

    private void StartAnimatedRoll()
    {
        ResetDiceState();
        isRolling = true;
        isFlying = true;
        hasLanded = false;
        flightProgress = 0f;

        resultText.text = "";
        if (rollNumberText) rollNumberText.text = "";
        if (diceHighlight) diceHighlight.SetActive(false);
        if (shadowProjector) shadowProjector.SetActive(true);

        GenerateTrajectory();
        StartCoroutine(AnimateFlight());

        audioSource.PlayOneShot(rollStartClip, 0.5f);
        InvokeRepeating(nameof(PlayRollingSound), 0.1f, 0.15f);

        rollTimer.Start();
    }

    /// <summary>
    /// Генерация траектории полёта кубика.
    /// Сначала пытается использовать заданные точки траектории,
    /// если их нет - генерирует случайную кривую.
    /// </summary>
    private void GenerateTrajectory()
    {
        if (trajectoryPoints != null && trajectoryPoints.Length > 1)
        {
            bool hasValidPoints = true;
            foreach (var point in trajectoryPoints)
            {
                if (point == null)
                {
                    hasValidPoints = false;
                    break;
                }
            }

            if (hasValidPoints)
            {
                calculatedPath = new Vector3[trajectoryPoints.Length];
                for (int i = 0; i < trajectoryPoints.Length; i++)
                {
                    calculatedPath[i] = trajectoryPoints[i].position;
                }
                return;
            }
        }

        GenerateRandomTrajectory();
    }

    /// <summary>
    /// Генерация случайной траектории с параболической кривой
    /// и небольшими боковыми колебаниями для естественности.
    /// </summary>
    private void GenerateRandomTrajectory()
    {
        int points = 15;
        calculatedPath = new Vector3[points];

        Vector3 startPos = transform.position;
        Vector3 direction = new Vector3(
            Random.Range(-1f, 1f),
            0,
            Random.Range(-1f, 1f)
        ).normalized * Random.Range(1.5f, 3f);

        float maxHeight = rollHeight + Random.Range(-0.5f, 0.5f);
        Vector3 endPos = startPos + direction;

        for (int i = 0; i < points; i++)
        {
            float t = i / (float)(points - 1);

            Vector3 xzPos = Vector3.Lerp(startPos, endPos, t);
            float height = heightCurve.Evaluate(t) * maxHeight;

            // Боковые колебания для создания эффекта "кручения" в воздухе
            float offsetX = Mathf.Sin(t * 3f) * 0.2f;
            float offsetZ = Mathf.Cos(t * 2.5f) * 0.2f;

            calculatedPath[i] = new Vector3(
                xzPos.x + offsetX,
                startPos.y + height,
                xzPos.z + offsetZ
            );
        }
    }

    /// <summary>
    /// Анимация полёта кубика по траектории.
    /// Кубик движется по кривой, вращается, и постепенно переходит к физике.
    /// </summary>
    private IEnumerator AnimateFlight()
    {
        float startTime = Time.time;
        float duration = flightDuration;
        Vector3 startRotation = transform.eulerAngles;

        while (flightProgress < 1f)
        {
            float rawProgress = (Time.time - startTime) / duration;
            flightProgress = speedCurve.Evaluate(Mathf.Min(rawProgress, 1f));

            Vector3 position = GetPositionOnPath(flightProgress);
            Vector3 rotation = GetRotationOnPath(flightProgress, startRotation);

            transform.position = position;
            transform.rotation = Quaternion.Euler(rotation);

            UpdateShadow();

            // Постепенное смешивание с физикой: начиная с определённой точки
            // кубик начинает взаимодействовать с физическим движком
            if (flightProgress > physicsBlendStart) BlendWithPhysics();

            yield return null;
        }

        isFlying = false;
        EnablePhysicsForLanding();
    }

    private Vector3 GetPositionOnPath(float t)
    {
        if (calculatedPath == null || calculatedPath.Length < 2) return transform.position;

        // Вычисление позиции на кривой с учётом длины сегментов
        float totalLength = 0f;
        float[] segmentLengths = new float[calculatedPath.Length - 1];

        for (int i = 0; i < calculatedPath.Length - 1; i++)
        {
            segmentLengths[i] = Vector3.Distance(calculatedPath[i], calculatedPath[i + 1]);
            totalLength += segmentLengths[i];
        }

        float targetDistance = t * totalLength;
        float accumulatedDistance = 0f;

        for (int i = 0; i < segmentLengths.Length; i++)
        {
            if (accumulatedDistance + segmentLengths[i] >= targetDistance)
            {
                float segmentT = (targetDistance - accumulatedDistance) / segmentLengths[i];
                return Vector3.Lerp(calculatedPath[i], calculatedPath[i + 1], segmentT);
            }
            accumulatedDistance += segmentLengths[i];
        }

        return calculatedPath[calculatedPath.Length - 1];
    }

    private Vector3 GetRotationOnPath(float t, Vector3 startRotation)
    {
        // Вращение вокруг осей с заданным количеством оборотов
        float spinX = startRotation.x + spinRotations.x * 360f * t;
        float spinY = startRotation.y + spinRotations.y * 360f * t;
        float spinZ = startRotation.z + spinRotations.z * 360f * t;

        // Добавление "дрожания" для реалистичности
        float wobbleX = Mathf.Sin(t * 10f) * 5f;
        float wobbleZ = Mathf.Cos(t * 8f) * 5f;

        return new Vector3(spinX + wobbleX, spinY, spinZ + wobbleZ);
    }

    /// <summary>
    /// Плавный переход от кинематического движения к физическому.
    /// Применяется в конце полёта для реалистичного приземления.
    /// </summary>
    private void BlendWithPhysics()
    {
        float blendWeight = (flightProgress - physicsBlendStart) / (1f - physicsBlendStart);

        if (blendWeight > 0.3f)
        {
            rb.isKinematic = false;
            rb.linearVelocity = Vector3.zero;

            float height = transform.position.y - landingHeight;
            if (height < 0.5f)
            {
                rb.AddForce(Vector3.down * height * 10f, ForceMode.Impulse);
                rb.AddTorque(Random.insideUnitSphere * 2f, ForceMode.Impulse);
            }
        }
    }

    private void EnablePhysicsForLanding()
    {
        rb.isKinematic = false;
        rb.AddForce(Vector3.down * 0.5f, ForceMode.Impulse);
        rb.AddTorque(Random.insideUnitSphere * 3f, ForceMode.Impulse);
        hasLanded = true;
    }

    private void ShowTrajectory()
    {
        if (trajectoryLine == null) return;

        if (calculatedPath == null) GenerateTrajectory();

        trajectoryLine.gameObject.SetActive(true);
        trajectoryLine.positionCount = calculatedPath.Length;
        trajectoryLine.SetPositions(calculatedPath);

        // Градиент от жёлтого к оранжевому с прозрачностью
        Gradient gradient = new Gradient();
        gradient.SetKeys(
            new GradientColorKey[] {
                new GradientColorKey(Color.yellow, 0f),
                new GradientColorKey(new Color(1f, 0.7f, 0.2f), 0.5f),
                new GradientColorKey(new Color(1f, 0.4f, 0.1f), 1f)
            },
            new GradientAlphaKey[] {
                new GradientAlphaKey(0.8f, 0f),
                new GradientAlphaKey(0.5f, 0.5f),
                new GradientAlphaKey(0.1f, 1f)
            }
        );
        trajectoryLine.colorGradient = gradient;
    }

    #endregion

    #region Bounce & Slide

    /// <summary>
    /// Обработка отскока кубика от поверхностей.
    /// Использует отражение скорости с затуханием и случайным разбросом.
    /// </summary>
    private void HandleBounce(Collision col)
    {
        Vector3 normal = col.contacts[0].normal;
        Vector3 velocity = rb.linearVelocity;
        Vector3 angularVel = rb.angularVelocity;

        bool isGround = normal.y > 0.7f;
        float damping = isGround ? groundBounceDamping : bounceDamping;

        float speed = velocity.magnitude;
        if (speed > minBounceHeight)
        {
            // Отражение вектора скорости с затуханием
            Vector3 reflectedVelocity = Vector3.Reflect(velocity, normal);
            reflectedVelocity *= damping;
            reflectedVelocity += Random.insideUnitSphere * 0.2f;

            if (reflectedVelocity.magnitude < minBounceHeight)
            {
                reflectedVelocity = reflectedVelocity.normalized * minBounceHeight * 0.5f;
            }

            rb.linearVelocity = reflectedVelocity;
            rb.angularVelocity = angularVel * angularBounceDamping;
            rb.AddTorque(Random.insideUnitSphere * 2f, ForceMode.Impulse);

            if (isGround) SpawnDustEffect(col);
        }
        else
        {
            rb.linearVelocity *= 0.1f;
        }

        if (isGround && speed < stopThreshold * 1.5f) hasLanded = true;
    }

    private void StartSlide()
    {
        if (isSliding) return;

        isSliding = true;
        isRolling = false;

        slideVelocity = rb.linearVelocity;
        rb.isKinematic = true;

        targetPosition = originPosition;

        if (slideClip) audioSource.PlayOneShot(slideClip, 0.3f);

        slideTimer.Start();
        DOVirtual.DelayedCall(0.1f, PlayLandingEffect);
    }

    private void UpdateSlide()
    {
        if (!isSliding) return;

        float progress = slideTimer.Progress;
        float easedProgress = Mathf.SmoothStep(0, 1, progress);

        Vector3 currentPos = Vector3.Lerp(transform.position, targetPosition, easedProgress * 0.95f);
        transform.position = currentPos;

        rb.angularVelocity *= (1 - Time.deltaTime * 3f);

        // Лёгкое покачивание при скольжении
        float wobble = Mathf.Sin(progress * Mathf.PI * 4) * 0.5f * (1 - progress);
        transform.Rotate(Vector3.up, wobble * Time.deltaTime * 10f);
    }

    #endregion

    #region Finalize

    private void FinalizeRoll()
    {
        isSliding = false;
        rollTimer.Stop();
        slideTimer.Stop();

        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        rb.linearDamping = 10f;
        rb.angularDamping = 10f;

        CancelInvoke(nameof(PlayRollingSound));
        audioSource.Stop();

        int rollResult = diceSides.GetMatch();
        lastRollResult = rollResult;
        if (showDebugLogs) Debug.Log($"🎲 Dice rolled {rollResult}");

        // Обновление DC если включена рандомизация
        if (randomizeDC)
        {
            difficultyClass = Random.Range(1, 21);
            UpdateCheckUITexts();
        }

        bool isCritical = (rollResult == 20 || rollResult == 1);

        ShowRollNumber(rollResult);
        if (resultCanvasGroup) resultCanvasGroup.gameObject.SetActive(false);

        // Критические результаты показываются сразу, для остальных ожидается модификатор
        if (isCritical)
        {
            ApplyModifier(0);
        }
        else
        {
            OnRollCompleted?.Invoke(rollResult, isCritical);
        }

        if (shadowProjector) shadowProjector.SetActive(false);
    }

    private void ShowRollNumber(int number)
    {
        if (rollNumberText)
        {
            rollNumberText.text = number.ToString();
            rollNumberText.color = Color.white;
            rollNumberText.transform.localScale = Vector3.zero;
            numberScaleTween?.Kill();
            numberScaleTween = rollNumberText.transform
                .DOScale(Vector3.one, 0.6f)
                .SetEase(Ease.OutBack)
                .SetDelay(0.1f);
        }
        if (resultText) resultText.text = "";
    }

    /// <summary>
    /// Применение модификатора к результату броска.
    /// Вычисляет итоговый статус: Critical Success, Success, Failure, Critical Failure.
    /// </summary>
    public void ApplyModifier(int modifierValue)
    {
        int total = lastRollResult + modifierValue;
        bool isCriticalSuccess = (lastRollResult == 20);
        bool isCriticalFailure = (lastRollResult == 1);
        bool isSuccess;

        // Определение успеха: критический успех всегда успешен, критический провал всегда провален
        if (isCriticalSuccess)
            isSuccess = true;
        else if (isCriticalFailure)
            isSuccess = false;
        else
            isSuccess = (total >= difficultyClass);

        string status;
        Color statusColor;
        if (isCriticalSuccess)
        {
            status = "Critical Success!";
            statusColor = Color.yellow;
            SpawnSuccessEffect();
        }
        else if (isCriticalFailure)
        {
            status = "Critical Failure!";
            statusColor = Color.red;
            SpawnFailureEffect();
        }
        else if (isSuccess)
        {
            status = "Success!";
            statusColor = Color.green;
            SpawnSuccessEffect();
        }
        else
        {
            status = "Failure!";
            statusColor = Color.red;
            SpawnFailureEffect();
        }

        // Обновление числа с анимацией встряхивания
        if (rollNumberText)
        {
            rollNumberText.text = total.ToString();
            rollNumberText.transform.DOPunchScale(Vector3.one * 0.1f, 0.3f);
        }

        PlayResultReveal(status, statusColor);
        UpdateResultText(status, statusColor);
    }

    private void UpdateResultText(string status, Color color)
    {
        if (resultText == null) return;
        resultText.text = status;
        resultText.color = color;
        resultText.transform.localScale = Vector3.zero;
        resultScaleTween?.Kill();
        resultScaleTween = resultText.transform
            .DOScale(Vector3.one, 0.6f)
            .SetEase(Ease.OutBack)
            .SetDelay(0.2f);
    }

    private void PlayResultReveal(string status, Color color)
    {
        DOVirtual.DelayedCall(0.3f, () => RevealResult(status, color));
        audioSource.PlayOneShot(resultRevealClip, 0.8f);
    }

    private void RevealResult(string status, Color color)
    {
        if (resultCanvasGroup)
        {
            resultCanvasGroup.gameObject.SetActive(true);
            resultCanvasGroup.alpha = 0f;
            resultFadeTween?.Kill();
            resultFadeTween = resultCanvasGroup
                .DOFade(1f, 0.5f)
                .SetEase(Ease.OutCubic);
        }
        if (resultText)
        {
            resultText.text = status;
            resultText.color = color;
        }
    }

    private void SpawnSuccessEffect()
    {
        if (successParticles)
        {
            var ps = Instantiate(successParticles, transform.position, Quaternion.identity);
            ps.transform.DOScale(1.5f, 0.5f).SetEase(Ease.OutBack);
            Destroy(ps, 2f);
        }
        if (sparkleEffect)
        {
            var sparks = Instantiate(sparkleEffect, transform.position, Quaternion.identity);
            sparks.transform.DOScale(2f, 0.5f).SetEase(Ease.OutBack);
            Destroy(sparks, 2f);
        }
    }

    private void SpawnFailureEffect()
    {
        if (failureParticles)
        {
            var ps = Instantiate(failureParticles, transform.position, Quaternion.identity);
            ps.transform.DOScale(1.5f, 0.5f).SetEase(Ease.OutBack);
            Destroy(ps, 2f);
        }
    }

    #endregion

    #region Effects & Audio

    private void PlayImpactSound(Collision col)
    {
        float speed = rb.linearVelocity.magnitude;
        float volume = Mathf.Clamp(speed / 15f, 0.1f, 0.8f);
        float pitch = Random.Range(minPitch, maxPitch);

        AudioClip clip = null;
        if (col.contacts[0].normal.y > 0.7f)
        {
            if (bounceClips.Length > 0) clip = bounceClips[Random.Range(0, bounceClips.Length)];
        }
        else if (speed > 5f)
        {
            if (impactClips.Length > 0) clip = impactClips[Random.Range(0, impactClips.Length)];
        }

        if (clip)
        {
            audioSource.pitch = pitch;
            audioSource.PlayOneShot(clip, volume);
            audioSource.pitch = 1f;
        }
    }

    private void PlayRollingSound()
    {
        if (!isRolling || isSliding || isFlying) return;
        float speed = rb.linearVelocity.magnitude;
        float volume = Mathf.Clamp(speed / 10f, 0.05f, 0.4f);
        if (volume > 0.05f)
        {
            audioSource.pitch = 0.8f + speed * 0.02f;
            audioSource.PlayOneShot(rollLoopClip, volume);
            audioSource.pitch = 1f;
        }
    }

    private void SpawnDustEffect(Collision col)
    {
        if (!dustEffect) return;
        Vector3 position = col.contacts[0].point;
        float speed = rb.linearVelocity.magnitude;
        float scale = Mathf.Clamp(speed / 10f, 0.1f, 1f) * dustScale;
        var dust = Instantiate(dustEffect, position, Quaternion.LookRotation(Vector3.up, col.contacts[0].normal));
        dust.transform.localScale = Vector3.one * scale;
        dust.transform.DOScale(Vector3.zero, 0.5f)
            .SetEase(Ease.InCubic)
            .OnComplete(() => Destroy(dust));
    }

    private void PlayLandingEffect()
    {
        if (dustEffect)
        {
            var dust = Instantiate(dustEffect, transform.position, Quaternion.identity);
            dust.transform.localScale = Vector3.one * 0.3f;
            dust.transform.DOScale(Vector3.zero, 0.5f)
                .SetEase(Ease.InCubic)
                .OnComplete(() => Destroy(dust));
        }
    }

    /// <summary>
    /// Обновление тени кубика: проецируется на ближайшую поверхность.
    /// </summary>
    private void UpdateShadow()
    {
        if (!shadowProjector) return;
        RaycastHit hit;
        if (Physics.Raycast(transform.position, Vector3.down, out hit, 10f))
        {
            shadowProjector.transform.position = hit.point + Vector3.up * 0.05f;
            shadowProjector.transform.rotation = Quaternion.LookRotation(Vector3.up);
            float height = Vector3.Distance(transform.position, hit.point);
            float alpha = Mathf.Clamp(1 - height / 3f, 0.1f, 1f);
            var renderer = shadowProjector.GetComponent<Renderer>();
            if (renderer && renderer.material)
            {
                Color color = renderer.material.color;
                color.a = alpha;
                renderer.material.color = color;
            }
        }
    }

    #endregion

    #region Utilities

    private void ResetDiceState()
    {
        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        rb.isKinematic = false;
        transform.position = originPosition;
        transform.rotation = Quaternion.identity;
        isRolling = false;
        isSliding = false;
        isFlying = false;
        hasLanded = false;
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        UpdateCheckUITexts();
    }
#endif

    private void OnDestroy()
    {
        CancelInvoke();
        resultScaleTween?.Kill();
        resultFadeTween?.Kill();
        glowPulseTween?.Kill();
        chargeScaleTween?.Kill();
        chargeRotateTween?.Kill();
        numberScaleTween?.Kill();
        DOTween.KillAll();
    }

    #endregion
}