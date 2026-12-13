using System.Collections;
using UnityEngine;

/// <summary>
/// Kẻ thù: Chim (bay ngang, đạp được) / Quái gai (đứng yên, không đạp được) / Quái bóng (lơ lửng, né)
/// / Robot (tuần tra, đạp được) / Mây sấm (phóng sét theo chu kỳ, có cảnh báo).
/// </summary>
public class Enemy : MonoBehaviour
{
    private enum StormPhase { Idle, Warning, Strike }

    private const float StormIdle = 1.6f, StormWarn = 1.0f, StormStrike = 0.45f;
    private const float BoltLength = 7f, BoltHalfWidth = 0.28f;

    public EnemyKind Kind { get; private set; }
    public bool Stompable { get; private set; }
    public bool IsDead { get; private set; }
    // Hộp va chạm của kẻ thù, tính theo vị trí hiện tại và kích thước thân.
    public Bounds Body { get { return new Bounds(transform.position, bodySize); } }

    private SpriteRenderer sr;
    private Vector3 bodySize;
    private float halfScreenW, baseX, baseY, t, speed, range, dir = 1f, minX, maxX;
    private string alertSfx;
    private bool alerted;

    // Mây sấm
    private StormPhase phase = StormPhase.Idle;
    private float stormClock;
    private GameObject bolt;
    private SpriteRenderer boltSr;
    private float boltTopOffset;

    // Hàm static tạo GameObject kẻ thù mới, gắn component Enemy và cấu hình; trả về kẻ thù đó.
    public static Enemy Create(Transform parent, EnemyKind kind, Sprite sprite, Vector2 pos,
                               float halfScreenW, System.Random rng, float patrolMinX = 0f, float patrolMaxX = 0f)
    {
        var go = new GameObject("Enemy_" + kind);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        var e = go.AddComponent<Enemy>();
        e.Setup(kind, sprite, halfScreenW, rng, patrolMinX, patrolMaxX);
        return e;
    }

    // Thiết lập kẻ thù theo loại: sprite, kích thước, tốc độ, phạm vi di chuyển, có đạp được hay không.
    private void Setup(EnemyKind kind, Sprite sprite, float halfW, System.Random rng, float pMin, float pMax)
    {
        Kind = kind;
        halfScreenW = halfW;
        // Lưu vị trí gốc để các chuyển động dao động tính quanh đó
        baseX = transform.position.x;
        baseY = transform.position.y;
        // Pha thời gian ngẫu nhiên để các kẻ thù cùng loại không chuyển động đồng bộ
        t = RandUtil.Range(rng, 0f, 6f);

        sr = gameObject.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingOrder = 8;

        // Hộp va chạm nhỏ hơn sprite (68%) để va chạm dễ chịu với người chơi
        var s = sprite.bounds.size;
        bodySize = new Vector3(s.x * 0.68f, s.y * 0.68f, 10f);

        // Thông số riêng từng loại: tốc độ, hướng, phạm vi, đạp được hay không và âm thanh cảnh báo
        switch (kind)
        {
            case EnemyKind.Bird:
                speed = RandUtil.Range(rng, 1.8f, 3.2f);
                // Hướng ban đầu ngẫu nhiên: trái (-1) hoặc phải (1)
                dir = rng.NextDouble() < 0.5 ? -1f : 1f;
                Stompable = true;
                alertSfx = "bird_chirp";
                break;
            case EnemyKind.Ghost:
                speed = RandUtil.Range(rng, 0.7f, 1.1f);
                range = RandUtil.Range(rng, 0.8f, 1.6f);
                alertSfx = "ghost_wail";
                break;
            case EnemyKind.Robot:
                speed = RandUtil.Range(rng, 0.8f, 1.2f);
                minX = pMin; maxX = pMax;
                dir = rng.NextDouble() < 0.5 ? -1f : 1f;
                Stompable = true;
                alertSfx = "robot_beep";
                break;
            case EnemyKind.StormCloud:
                // Mây sấm tạo tia sét và bắt đầu chu kỳ ở thời điểm ngẫu nhiên
                BuildBolt(sprite);
                stormClock = RandUtil.Range(rng, 0f, StormIdle);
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
        float dt = Time.deltaTime;
        t += dt;
        // Lấy vị trí ra biến cục bộ, sửa rồi gán lại ở cuối (vì transform.position là struct)
        var pos = transform.position;

        // Mỗi loại kẻ thù có kiểu di chuyển riêng
        switch (Kind)
        {
            case EnemyKind.Bird:
                {
                    // Chim bay ngang theo hướng dir
                    pos.x += dir * speed * dt;
                    float edge = halfScreenW + 0.8f;
                    // Bay ra khỏi mép màn hình thì xuất hiện lại ở mép đối diện
                    if (pos.x > edge) pos.x = -edge;
                    else if (pos.x < -edge) pos.x = edge;
                    sr.flipX = dir > 0f;          // hình gốc quay mặt sang trái; nếu ngược thì đổi dấu
                    break;
                }
            case EnemyKind.Ghost:
                // Quái bóng lắc ngang theo sin quanh baseX, và nhấp nhô dọc nhẹ
                pos.x = baseX + Mathf.Sin(t * speed) * range;
                pos.y = baseY + Mathf.Sin(t * 1.7f) * 0.3f;
                // Quay mặt theo hướng chuyển động (đạo hàm của sin là cos)
                sr.flipX = Mathf.Cos(t * speed) > 0f;
                break;
            case EnemyKind.Robot:
                pos.x += dir * speed * dt;
                // Robot chạm biên phải/trái của phạm vi tuần tra thì quay đầu
                if (pos.x > maxX) { pos.x = maxX; dir = -1f; }
                else if (pos.x < minX) { pos.x = minX; dir = 1f; }
                sr.flipX = dir > 0f;
                break;
            case EnemyKind.StormCloud:
                // Mây sấm: cập nhật chu kỳ sét; ref để hàm sửa trực tiếp pos
                UpdateStorm(dt, ref pos);
                break;
        }
        // Gán vị trí mới đã tính về transform
        transform.position = pos;

        // Phát âm thanh đặc trưng 1 lần khi vừa xuất hiện trong màn hình
        if (!alerted && alertSfx != null)
        {
            // Camera.main là camera chính; có thể null nên phải kiểm tra
            var cam = Camera.main;
            // Kẻ thù đã lọt vào vùng nhìn thấy (thấp hơn mép trên camera) thì phát âm thanh
            if (cam != null && pos.y < cam.transform.position.y + cam.orthographicSize)
            {
                alerted = true;
                AudioManager.Play(alertSfx);
            }
        }
    }

    // ====================== Mây sấm ======================
    // Tạo object tia sét (con của mây sấm) dùng để cảnh báo và đánh.
    private void BuildBolt(Sprite cloud)
    {
        // Độ lệch từ tâm mây đến đỉnh tia sét
        boltTopOffset = cloud.bounds.extents.y * 0.6f;
        bolt = new GameObject("Bolt");
        bolt.transform.SetParent(transform, false);
        // Đặt tia sét nằm ngay dưới mây, tâm cách mây nửa chiều dài tia
        bolt.transform.localPosition = new Vector3(0f, -boltTopOffset - BoltLength * 0.5f, 0f);
        boltSr = bolt.AddComponent<SpriteRenderer>();
        boltSr.sprite = GameFx.White;
        boltSr.sortingOrder = 7;
        // Ẩn tia sét cho tới khi cần dùng
        bolt.SetActive(false);
    }

    // Cập nhật trạng thái mây sấm theo thời gian: chờ → cảnh báo → đánh sét, đồng thời đổi màu/độ rộng tia và rung mây.
    private void UpdateStorm(float dt, ref Vector3 pos)
    {
        // Bước 1: cộng dồn đồng hồ, lấy phần dư theo chu kỳ (toán tử %) để lặp vô hạn
        stormClock += dt;
        float cycle = StormIdle + StormWarn + StormStrike;
        float c = stormClock % cycle;
        // Bước 2: xác định pha hiện tại theo vị trí trong chu kỳ: chờ → cảnh báo → đánh
        StormPhase next = c < StormIdle ? StormPhase.Idle
                        : c < StormIdle + StormWarn ? StormPhase.Warning
                        : StormPhase.Strike;

        // Bước 3: chỉ khi đổi pha mới phát âm thanh, bật/tắt tia và đổi hình dạng tia
        if (next != phase)
        {
            phase = next;
            if (phase == StormPhase.Warning) AudioManager.Play("thunder_warning");
            // Tia sét chỉ hiện khi không ở pha chờ
            bolt.SetActive(phase != StormPhase.Idle);
            if (phase == StormPhase.Warning)
            {
                bolt.transform.localScale = new Vector3(0.1f, BoltLength, 1f);
                boltSr.color = new Color(1f, 0.95f, 0.4f, 0.3f);      // vạch cảnh báo mờ
            }
            else if (phase == StormPhase.Strike)
            {
                bolt.transform.localScale = new Vector3(BoltHalfWidth * 2f, BoltLength, 1f);
                boltSr.color = new Color(1f, 0.97f, 0.55f, 1f);       // tia sét thật
            }
        }

        // Bước 4: pha cảnh báo thì mây rung ngang nhẹ, pha khác thì đứng yên tại baseX
        if (phase == StormPhase.Warning)
            pos.x = baseX + Mathf.Sin(t * 40f) * 0.04f;               // mây rung báo hiệu
        else
            pos.x = baseX;
    }

    /// <summary>Tia sét đang đánh trúng hộp va chạm này?</summary>
    public bool LightningHits(Bounds box)
    {
        // Chỉ gây sát thương khi mây còn sống, đúng loại mây sấm và đang ở pha đánh
        if (IsDead || Kind != EnemyKind.StormCloud || phase != StormPhase.Strike) return false;
        var p = transform.position;
        // Dựng hộp va chạm của tia sét: nằm dưới mây, rộng 2*BoltHalfWidth, dài BoltLength
        var b = new Bounds(new Vector3(p.x, p.y - boltTopOffset - BoltLength * 0.5f, 0f),
                           new Vector3(BoltHalfWidth * 2f, BoltLength, 10f));
        // Intersects trả về true nếu hai hộp chồng lên nhau
        return b.Intersects(box);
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
        // tt là thời gian đã trôi qua, dur là tổng thời gian hiệu ứng; s0 là kích thước ban đầu
        float tt = 0f, dur = 0.25f;
        Vector3 s0 = transform.localScale;
        while (tt < dur)
        {
            // Cộng dồn thời gian giữa các frame
            tt += Time.deltaTime;
            // k là tiến độ hiệu ứng từ 0 đến 1 (Clamp01 kẹp trong đoạn 0..1)
            float k = Mathf.Clamp01(tt / dur);
            // Chiều cao co về 0 (dẹt), chiều rộng nở thêm 30%
            transform.localScale = new Vector3(s0.x * (1f + k * 0.3f), s0.y * (1f - k), 1f);
            // Alpha giảm dần về 0 nên kẻ thù mờ dần
            sr.color = new Color(1f, 1f, 1f, 1f - k);
            // yield return null: chờ sang frame kế tiếp rồi chạy tiếp
            yield return null;
        }
        Destroy(gameObject);
    }
}
