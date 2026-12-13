using System.Collections;
using UnityEngine;

/// <summary>
/// Một bục nhảy: Cỏ / Lò xo / Gỗ (vỡ sau 1 lần nảy) / Băng (trượt) / Di chuyển.
/// Dựng hoàn toàn bằng code, không cần prefab. Bục rộng = ghép 2 sprite cạnh nhau.
/// </summary>
public class Platform : MonoBehaviour
{
    // Mặt bục = tâm sprite + extents.y * hệ số. Nếu mèo nhìn như "lún" vào bục thì tăng, "lơ lửng" thì giảm.
    private const float SurfaceFactor = 0.55f;

    public PlatformKind Kind { get; private set; }
    public float HalfWidth { get; private set; }
    public bool IsBroken { get; private set; }
    // Độ cao mặt trên của bục (vị trí hiện tại cộng độ lệch mặt bục).
    public float SurfaceY { get { return transform.position.y + surfaceOffset; } }

    private float surfaceOffset;
    private float baseX, range, speed, phase;
    private SpriteRenderer[] renders;

    // Hàm static tạo GameObject bục mới, gắn component Platform và cấu hình nó; trả về bục vừa tạo.
    public static Platform Create(Transform parent, PlatformKind kind, Sprite sprite, int segments,
                                  Vector2 pos, float halfScreenW, System.Random rng)
    {
        var go = new GameObject("Platform_" + kind);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        var p = go.AddComponent<Platform>();
        p.Setup(kind, sprite, Mathf.Max(1, segments), halfScreenW, rng);
        return p;
    }

    // Thiết lập bục: dựng sprite theo số đoạn, tính độ rộng, độ cao mặt bục và thông số dao động nếu là bục di chuyển.
    private void Setup(PlatformKind kind, Sprite sprite, int segments, float halfScreenW, System.Random rng)
    {
        Kind = kind;
        // Bước 1: tính độ rộng một đoạn và tổng độ rộng (các đoạn chồng lên nhau một chút để không hở)
        float segW = sprite.bounds.size.x;
        float overlap = 0.1f;
        float totalW = segW * segments - overlap * (segments - 1);

        // HalfWidth là nửa độ rộng dùng để va chạm (nhân 0.95 cho thu hẹp nhẹ); surfaceOffset là độ cao mặt bục so với tâm
        HalfWidth = totalW * 0.5f * 0.95f;
        surfaceOffset = sprite.bounds.extents.y * SurfaceFactor;

        // Bước 2: mỗi đoạn là một object con có SpriteRenderer, xếp từ trái sang phải
        renders = new SpriteRenderer[segments];
        for (int i = 0; i < segments; i++)
        {
            var child = new GameObject("Seg" + i);
            child.transform.SetParent(transform, false);
            // Vị trí x của đoạn thứ i: bắt đầu từ mép trái rồi cộng dần (độ rộng đoạn - phần chồng)
            child.transform.localPosition = new Vector3(-totalW * 0.5f + segW * 0.5f + i * (segW - overlap), 0f, 0f);
            var sr = child.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = 0;
            renders[i] = sr;
        }

        // Bước 3: bục di chuyển cần thông số dao động qua lại
        if (kind == PlatformKind.Moving)
        {
            range = RandUtil.Range(rng, 1.0f, 1.8f);
            speed = RandUtil.Range(rng, 0.8f, 1.4f);
            phase = RandUtil.Range(rng, 0f, Mathf.PI * 2f);
            // Giới hạn baseX để bục không trượt ra ngoài mép màn hình
            float lim = Mathf.Max(0f, halfScreenW - HalfWidth - range);
            baseX = Mathf.Clamp(transform.position.x, -lim, lim);
        }
    }

    // Unity gọi mỗi frame: cập nhật chuyển động của bục (ví dụ bục di động trượt qua lại).
    private void Update()
    {
        // Bục di chuyển còn nguyên thì dao động ngang theo hình sin quanh baseX
        if (Kind == PlatformKind.Moving && !IsBroken)
        {
            var pos = transform.position;
            pos.x = baseX + Mathf.Sin(Time.time * speed + phase) * range;
            transform.position = pos;
        }
    }

    /// <summary>Mèo đang rơi từ trên xuống và chạm mặt bục này?</summary>
    public bool TryLand(float prevFeetY, float feetY, float x, float feetHalfW)
    {
        // Bục đã vỡ thì không còn đỡ được mèo
        if (IsBroken) return false;
        float top = SurfaceY;
        // Mèo chưa từng ở trên mặt bục ở frame trước (prevFeetY thấp hơn mặt bục) hoặc chân vẫn ở trên mặt bục thì chưa tính là đáp xuống
        if (prevFeetY < top - 0.12f || feetY > top) return false;
        // Kiểm tra theo chiều ngang: chân mèo nằm trong phạm vi bục
        return Mathf.Abs(x - transform.position.x) <= HalfWidth + feetHalfW;
    }

    /// <summary>Gọi khi mèo đáp xuống. Trả về vận tốc nảy lên.</summary>
    public float OnLanded(PlayerController player)
    {
        // Mỗi loại bục có âm thanh và hiệu ứng riêng, rồi trả về vận tốc nảy tương ứng
        switch (Kind)
        {
            case PlatformKind.Spring:
                AudioManager.Play("jump_spring");
                StartCoroutine(Squash(0.55f));
                return GameConfig.SpringVelocity;

            case PlatformKind.Wood:
                AudioManager.Play("wood_break");
                Break();
                return GameConfig.JumpVelocity;

            case PlatformKind.Ice:
                AudioManager.Play("ice_slide");
                player.StartIceSlide();
                return GameConfig.JumpVelocity;

            case PlatformKind.Moving:
                AudioManager.Play("moving_platform");
                return GameConfig.JumpVelocity;

            default:
                AudioManager.Play("jump", 0.05f);
                return GameConfig.JumpVelocity;
        }
    }

    // ====================== Hiệu ứng ======================
    // Phá bục dễ vỡ: đánh dấu IsBroken và chạy hiệu ứng vỡ.
    private void Break()
    {
        // Đã vỡ rồi thì không vỡ lần nữa
        if (IsBroken) return;
        IsBroken = true;
        StartCoroutine(BreakRoutine());
    }

    // Coroutine hiệu ứng bục vỡ: rơi xuống, xoay và mờ dần trong 0.8 giây rồi hủy bục.
    private IEnumerator BreakRoutine()
    {
        float t = 0f, dur = 0.8f;
        while (t < dur)
        {
            t += Time.deltaTime;
            // Bục rơi xuống nhanh dần (tốc độ 4 + t*8)
            transform.position += Vector3.down * (4f + t * 8f) * Time.deltaTime;
            // Xoay bục quanh trục Z 90 độ mỗi giây
            transform.Rotate(0f, 0f, 90f * Time.deltaTime);
            // Độ trong suốt giảm dần từ 1 về 0 theo thời gian
            var c = new Color(1f, 1f, 1f, Mathf.Clamp01(1f - t / dur));
            // Áp màu mờ dần cho tất cả các đoạn sprite
            for (int i = 0; i < renders.Length; i++) renders[i].color = c;
            // yield return null: tạm dừng đến frame kế tiếp rồi chạy tiếp vòng lặp
            yield return null;
        }
        // Hết hiệu ứng thì hủy bục
        Destroy(gameObject);
    }

    // Coroutine hiệu ứng lò xo: bục bị dẹt theo chiều cao (scale Y) rồi phục hồi lại kích thước cũ.
    private IEnumerator Squash(float minY)
    {
        float t = 0f, dur = 0.28f;
        while (t < dur)
        {
            // k là tiến độ hiệu ứng từ 0 đến 1
            t += Time.deltaTime;
            float k = t / dur;
            // 30% đầu: ép chiều cao từ 1 xuống minY; 70% sau: bật lại từ minY lên 1 (Lerp nội suy tuyến tính)
            float sy = k < 0.3f ? Mathf.Lerp(1f, minY, k / 0.3f) : Mathf.Lerp(minY, 1f, (k - 0.3f) / 0.7f);
            transform.localScale = new Vector3(1f, sy, 1f);
            yield return null;
        }
        // Trả về kích thước ban đầu để tránh sai lệch do làm tròn
        transform.localScale = Vector3.one;
    }
}
