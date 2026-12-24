using System.Collections;
using UnityEngine;

/// <summary>
/// Kẻ thù: Chim (bay ngang, đạp được) / Quái gai (đứng yên, không đạp được) / Quái bóng (lơ lửng, né)
/// / Robot (tuần tra, đạp được) / Mây sấm (phóng sét theo chu kỳ, có cảnh báo).
/// </summary>
public class Enemy : MonoBehaviour
{
    private enum StormPhase { Idle, Warning, Strike }   // 3 pha của mây sấm: chờ -> cảnh báo -> phóng sét

    private const float StormIdleDuration = 1.6f, StormWarningDuration = 1.0f, StormStrikeDuration = 0.45f; // thời lượng (giây) từng pha mây sấm
    private const float LightningLength = 7f, LightningHalfWidth = 0.28f;                                    // chiều dài và nửa bề rộng tia sét

    public EnemyKind Kind { get; private set; }         // loại kẻ thù (Bird, Spike, Ghost, Robot, StormCloud)
    public bool Stompable { get; private set; }         // true = mèo có thể nhảy lên đầu để diệt (Chim, Robot)
    public bool IsDead { get; private set; }            // true = kẻ thù đã bị diệt
    // Hộp va chạm của kẻ thù, tính theo vị trí hiện tại và kích thước thân.
    public Bounds Body { get { return new Bounds(transform.position, bodySize); } }

    private SpriteRenderer spriteRenderer;              // component vẽ hình kẻ thù lên màn hình
    private Vector3 bodySize;                           // kích thước hộp va chạm thân kẻ thù (nhỏ hơn ảnh gốc 68%)
    private float halfScreenWidth, baseX, baseY, elapsedTime, moveSpeed, moveRange, moveDirection = 1f, patrolMinX, patrolMaxX; // nửa rộng màn hình, vị trí gốc (x, y), thời gian chạy, tốc độ, biên độ, hướng (-1/1), biên tuần tra trái/phải
    private string alertSoundName;                      // tên file âm thanh cảnh báo phát khi kẻ thù vào màn hình
    private bool hasPlayedAlert;                        // cờ đánh dấu đã phát âm thanh cảnh báo 1 lần chưa

    // Mây sấm
    private StormPhase stormPhase = StormPhase.Idle;    // pha hiện tại của mây sấm (Idle / Warning / Strike)
    private float stormTimer;                           // đồng hồ đếm thời gian trong chu kỳ phóng sét
    private GameObject lightningBoltObject;             // đối tượng tia sét con gắn dưới mây sấm
    private SpriteRenderer lightningBoltRenderer;       // component vẽ màu/độ mờ cho tia sét
    private float lightningTopOffset;                   // khoảng cách từ tâm mây xuống đỉnh tia sét

    // Hàm static tạo GameObject kẻ thù mới, gắn component Enemy và cấu hình; trả về kẻ thù đó.
    public static Enemy Create(Transform parent, EnemyKind kind, Sprite sprite, Vector2 spawnPosition,
                               float halfScreenWidth, System.Random randomGenerator, float patrolMinX = 0f, float patrolMaxX = 0f)
    {
        var enemyObject = new GameObject("Enemy_" + kind);
        enemyObject.transform.SetParent(parent, false);
        enemyObject.transform.position = spawnPosition;
        var enemy = enemyObject.AddComponent<Enemy>();
        enemy.Setup(kind, sprite, halfScreenWidth, randomGenerator, patrolMinX, patrolMaxX);
        return enemy;
    }

    // Thiết lập kẻ thù theo loại: sprite, kích thước, tốc độ, phạm vi di chuyển, có đạp được hay không.
    private void Setup(EnemyKind kind, Sprite sprite, float screenHalfWidth, System.Random randomGenerator, float minPatrolX, float maxPatrolX)
    {
        Kind = kind;
        halfScreenWidth = screenHalfWidth;
        // Lưu vị trí gốc để các chuyển động dao động tính quanh đó
        baseX = transform.position.x;
        baseY = transform.position.y;
        // Pha thời gian ngẫu nhiên để các kẻ thù cùng loại không chuyển động đồng bộ
        elapsedTime = RandUtil.Range(randomGenerator, 0f, 6f);

        spriteRenderer = gameObject.AddComponent<SpriteRenderer>();
        spriteRenderer.sprite = sprite;
        spriteRenderer.sortingOrder = 8;

        // Hộp va chạm nhỏ hơn sprite (68%) để va chạm dễ chịu với người chơi
        var spriteSize = sprite.bounds.size;
        bodySize = new Vector3(spriteSize.x * 0.68f, spriteSize.y * 0.68f, 10f);

        // Thông số riêng từng loại: tốc độ, hướng, phạm vi, đạp được hay không và âm thanh cảnh báo
        switch (kind)
        {
            case EnemyKind.Bird:
                moveSpeed = RandUtil.Range(randomGenerator, 1.8f, 3.2f);
                // Hướng ban đầu ngẫu nhiên: trái (-1) hoặc phải (1)
                moveDirection = randomGenerator.NextDouble() < 0.5 ? -1f : 1f;
                Stompable = true;
                alertSoundName = "bird_chirp";
                break;
            case EnemyKind.Ghost:
                moveSpeed = RandUtil.Range(randomGenerator, 0.7f, 1.1f);
                moveRange = RandUtil.Range(randomGenerator, 0.8f, 1.6f);
                alertSoundName = "ghost_wail";
                break;
            case EnemyKind.Robot:
                moveSpeed = RandUtil.Range(randomGenerator, 0.8f, 1.2f);
                patrolMinX = minPatrolX; patrolMaxX = maxPatrolX;
                moveDirection = randomGenerator.NextDouble() < 0.5 ? -1f : 1f;
                Stompable = true;
                alertSoundName = "robot_beep";
                break;
            case EnemyKind.StormCloud:
                // Mây sấm tạo tia sét và bắt đầu chu kỳ ở thời điểm ngẫu nhiên
                BuildBolt(sprite);
                stormTimer = RandUtil.Range(randomGenerator, 0f, StormIdleDuration);
                break;
            // Spike: đứng yên
        }
    }

    // ====================== Vòng lặp ======================
    // Unity gọi mỗi frame: di chuyển kẻ thù theo loại, phát âm cảnh báo, và xử lý mây sấm.
    private void Update()
    {
        // Kẻ thù đã chết thì ngừng cập nhật
        if (IsDead) return;
        float deltaTime = Time.deltaTime;
        elapsedTime += deltaTime;
        // Lấy vị trí ra biến cục bộ, sửa rồi gán lại ở cuối (vì transform.position là struct)
        var currentPosition = transform.position;

        // Mỗi loại kẻ thù có kiểu di chuyển riêng
        switch (Kind)
        {
            case EnemyKind.Bird:
                {
                    // Chim bay ngang theo hướng moveDirection
                    currentPosition.x += moveDirection * moveSpeed * deltaTime;
                    float screenEdgeX = halfScreenWidth + 0.8f;
                    // Bay ra khỏi mép màn hình thì xuất hiện lại ở mép đối diện
                    if (currentPosition.x > screenEdgeX) currentPosition.x = -screenEdgeX;
                    else if (currentPosition.x < -screenEdgeX) currentPosition.x = screenEdgeX;
                    spriteRenderer.flipX = moveDirection > 0f;          // hình gốc quay mặt sang trái; nếu ngược thì đổi dấu
                    break;
                }
            case EnemyKind.Ghost:
                // Quái bóng lắc ngang theo sin quanh baseX, và nhấp nhô dọc nhẹ
                currentPosition.x = baseX + Mathf.Sin(elapsedTime * moveSpeed) * moveRange;
                currentPosition.y = baseY + Mathf.Sin(elapsedTime * 1.7f) * 0.3f;
                // Quay mặt theo hướng chuyển động (đạo hàm của sin là cos)
                spriteRenderer.flipX = Mathf.Cos(elapsedTime * moveSpeed) > 0f;
                break;
            case EnemyKind.Robot:
                currentPosition.x += moveDirection * moveSpeed * deltaTime;
                // Robot chạm biên phải/trái của phạm vi tuần tra thì quay đầu
                if (currentPosition.x > patrolMaxX) { currentPosition.x = patrolMaxX; moveDirection = -1f; }
                else if (currentPosition.x < patrolMinX) { currentPosition.x = patrolMinX; moveDirection = 1f; }
                spriteRenderer.flipX = moveDirection > 0f;
                break;
            case EnemyKind.StormCloud:
                // Mây sấm: cập nhật chu kỳ sét; ref để hàm sửa trực tiếp currentPosition
                UpdateStorm(deltaTime, ref currentPosition);
                break;
        }
        // Gán vị trí mới đã tính về transform
        transform.position = currentPosition;

        // Phát âm thanh đặc trưng 1 lần khi vừa xuất hiện trong màn hình
        if (!hasPlayedAlert && alertSoundName != null)
        {
            // Camera.main là camera chính; có thể null nên phải kiểm tra
            var mainCamera = Camera.main;
            // Kẻ thù đã lọt vào vùng nhìn thấy (thấp hơn mép trên camera) thì phát âm thanh
            if (mainCamera != null && currentPosition.y < mainCamera.transform.position.y + mainCamera.orthographicSize)
            {
                hasPlayedAlert = true;
                AudioManager.Play(alertSoundName);
            }
        }
    }

    // ====================== Mây sấm ======================
    // Tạo object tia sét (con của mây sấm) dùng để cảnh báo và đánh.
    private void BuildBolt(Sprite cloudSprite)
    {
        // Độ lệch từ tâm mây đến đỉnh tia sét
        lightningTopOffset = cloudSprite.bounds.extents.y * 0.6f;
        lightningBoltObject = new GameObject("Bolt");
        lightningBoltObject.transform.SetParent(transform, false);
        // Đặt tia sét nằm ngay dưới mây, tâm cách mây nửa chiều dài tia
        lightningBoltObject.transform.localPosition = new Vector3(0f, -lightningTopOffset - LightningLength * 0.5f, 0f);
        lightningBoltRenderer = lightningBoltObject.AddComponent<SpriteRenderer>();
        lightningBoltRenderer.sprite = GameFx.White;
        lightningBoltRenderer.sortingOrder = 7;
        // Ẩn tia sét cho tới khi cần dùng
        lightningBoltObject.SetActive(false);
    }

    // Cập nhật trạng thái mây sấm theo thời gian: chờ → cảnh báo → đánh sét, đồng thời đổi màu/độ rộng tia và rung mây.
    private void UpdateStorm(float deltaTime, ref Vector3 currentPosition)
    {
        // Bước 1: cộng dồn đồng hồ, lấy phần dư theo chu kỳ (toán tử %) để lặp vô hạn
        stormTimer += deltaTime;
        float cycleDuration = StormIdleDuration + StormWarningDuration + StormStrikeDuration;
        float timeInCycle = stormTimer % cycleDuration;
        // Bước 2: xác định pha hiện tại theo vị trí trong chu kỳ: chờ → cảnh báo → đánh
        StormPhase nextPhase = timeInCycle < StormIdleDuration ? StormPhase.Idle
                        : timeInCycle < StormIdleDuration + StormWarningDuration ? StormPhase.Warning
                        : StormPhase.Strike;

        // Bước 3: chỉ khi đổi pha mới phát âm thanh, bật/tắt tia và đổi hình dạng tia
        if (nextPhase != stormPhase)
        {
            stormPhase = nextPhase;
            if (stormPhase == StormPhase.Warning) AudioManager.Play("thunder_warning");
            // Tia sét chỉ hiện khi không ở pha chờ
            lightningBoltObject.SetActive(stormPhase != StormPhase.Idle);
            if (stormPhase == StormPhase.Warning)
            {
                lightningBoltObject.transform.localScale = new Vector3(0.1f, LightningLength, 1f);
                lightningBoltRenderer.color = new Color(1f, 0.95f, 0.4f, 0.3f);      // vạch cảnh báo mờ
            }
            else if (stormPhase == StormPhase.Strike)
            {
                lightningBoltObject.transform.localScale = new Vector3(LightningHalfWidth * 2f, LightningLength, 1f);
                lightningBoltRenderer.color = new Color(1f, 0.97f, 0.55f, 1f);       // tia sét thật
            }
        }

        // Bước 4: pha cảnh báo thì mây rung ngang nhẹ, pha khác thì đứng yên tại baseX
        if (stormPhase == StormPhase.Warning)
            currentPosition.x = baseX + Mathf.Sin(elapsedTime * 40f) * 0.04f;               // mây rung báo hiệu
        else
            currentPosition.x = baseX;
    }

    /// <summary>Tia sét đang đánh trúng hộp va chạm này?</summary>
    public bool LightningHits(Bounds targetBounds)
    {
        // Chỉ gây sát thương khi mây còn sống, đúng loại mây sấm và đang ở pha đánh
        if (IsDead || Kind != EnemyKind.StormCloud || stormPhase != StormPhase.Strike) return false;
        var cloudPosition = transform.position;
        // Dựng hộp va chạm của tia sét: nằm dưới mây, rộng 2*LightningHalfWidth, dài LightningLength
        var lightningBounds = new Bounds(new Vector3(cloudPosition.x, cloudPosition.y - lightningTopOffset - LightningLength * 0.5f, 0f),
                           new Vector3(LightningHalfWidth * 2f, LightningLength, 10f));
        // Intersects trả về true nếu hai hộp chồng lên nhau
        return lightningBounds.Intersects(targetBounds);
    }

    // ====================== Bị đạp ======================
    // Gọi khi mèo đạp trúng: đánh dấu chết, phát âm thanh và chạy hiệu ứng biến mất.
    public void Kill()
    {
        // Chỉ xử lý lần đầu tiên bị đạp
        if (IsDead) return;
        IsDead = true;
        AudioManager.Play("enemy_stomp");
        StartCoroutine(DieRoutine());
    }

    // Coroutine hiệu ứng chết: thu dẹt và mờ dần trong 0.25 giây rồi Destroy.
    private IEnumerator DieRoutine()
    {
        // elapsed là thời gian đã trôi qua, duration là tổng thời gian hiệu ứng; initialScale là kích thước ban đầu
        float elapsed = 0f, duration = 0.25f;
        Vector3 initialScale = transform.localScale;
        while (elapsed < duration)
        {
            // Cộng dồn thời gian giữa các frame
            elapsed += Time.deltaTime;
            // progress là tiến độ hiệu ứng từ 0 đến 1 (Clamp01 kẹp trong đoạn 0..1)
            float progress = Mathf.Clamp01(elapsed / duration);
            // Chiều cao co về 0 (dẹt), chiều rộng nở thêm 30%
            transform.localScale = new Vector3(initialScale.x * (1f + progress * 0.3f), initialScale.y * (1f - progress), 1f);
            // Alpha giảm dần về 0 nên kẻ thù mờ dần
            spriteRenderer.color = new Color(1f, 1f, 1f, 1f - progress);
            // yield return null: chờ sang frame kế tiếp rồi chạy tiếp
            yield return null;
        }
        Destroy(gameObject);
    }
}
