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

    public PlatformKind Kind { get; private set; }        // loại bục (Grass, Spring, Wood, Ice, Moving)
    public float HalfWidth { get; private set; }          // nửa bề rộng vùng đáp chân của bục
    public bool IsBroken { get; private set; }            // true = bục gỗ đã bị đạp vỡ
    // Độ cao mặt trên của bục (vị trí hiện tại cộng độ lệch mặt bục).
    public float SurfaceY { get { return transform.position.y + surfaceOffset; } }

    private float surfaceOffset;                          // khoảng cách từ tâm sprite lên mặt trên của bục
    private float baseX, moveRange, moveSpeed, movePhase; // thông số bục di chuyển: tâm X gốc, biên độ, tốc độ, pha ban đầu
    private SpriteRenderer[] segmentRenderers;            // mảng SpriteRenderer của từng đoạn bục (dùng làm mờ khi vỡ)

    // [Factory Method] Hàm static tạo GameObject bục mới, gắn component Platform và cấu hình nó; trả về bục vừa tạo.
    public static Platform Create(Transform parent, PlatformKind kind, Sprite sprite, int segments,
                                  Vector2 spawnPosition, float halfScreenWidth, System.Random randomGenerator)
    {
        var platformObject = new GameObject("Platform_" + kind);
        platformObject.transform.SetParent(parent, false);
        platformObject.transform.position = spawnPosition;
        var platform = platformObject.AddComponent<Platform>();
        platform.Setup(kind, sprite, Mathf.Max(1, segments), halfScreenWidth, randomGenerator);
        return platform;
    }

    // Thiết lập bục: dựng sprite theo số đoạn, tính độ rộng, độ cao mặt bục và thông số dao động nếu là bục di chuyển.
    private void Setup(PlatformKind kind, Sprite sprite, int segments, float halfScreenWidth, System.Random randomGenerator)
    {
        Kind = kind;
        // Bước 1: tính độ rộng một đoạn và tổng độ rộng (các đoạn chồng lên nhau một chút để không hở)
        float segmentWidth = sprite.bounds.size.x;
        float overlap = 0.1f;
        float totalWidth = segmentWidth * segments - overlap * (segments - 1);

        // HalfWidth là nửa độ rộng dùng để va chạm (nhân 0.95 cho thu hẹp nhẹ); surfaceOffset là độ cao mặt bục so với tâm
        HalfWidth = totalWidth * 0.5f * 0.95f;
        surfaceOffset = sprite.bounds.extents.y * SurfaceFactor;

        // Bước 2: mỗi đoạn là một object con có SpriteRenderer, xếp từ trái sang phải
        segmentRenderers = new SpriteRenderer[segments];
        for (int i = 0; i < segments; i++)
        {
            var child = new GameObject("Seg" + i);
            child.transform.SetParent(transform, false);
            // Vị trí x của đoạn thứ i: bắt đầu từ mép trái rồi cộng dần (độ rộng đoạn - phần chồng)
            child.transform.localPosition = new Vector3(-totalWidth * 0.5f + segmentWidth * 0.5f + i * (segmentWidth - overlap), 0f, 0f);
            var spriteRenderer = child.AddComponent<SpriteRenderer>();
            spriteRenderer.sprite = sprite;
            spriteRenderer.sortingOrder = 0;
            segmentRenderers[i] = spriteRenderer;
        }

        // Bước 3: bục di chuyển cần thông số dao động qua lại
        if (kind == PlatformKind.Moving)
        {
            moveRange = RandUtil.Range(randomGenerator, 1.0f, 1.8f);
            moveSpeed = RandUtil.Range(randomGenerator, 0.8f, 1.4f);
            movePhase = RandUtil.Range(randomGenerator, 0f, Mathf.PI * 2f);
            // Giới hạn baseX để bục không trượt ra ngoài mép màn hình
            float maxOffsetX = Mathf.Max(0f, halfScreenWidth - HalfWidth - moveRange);
            baseX = Mathf.Clamp(transform.position.x, -maxOffsetX, maxOffsetX);
        }
    }

    // Unity gọi mỗi frame: cập nhật chuyển động của bục (ví dụ bục di động trượt qua lại).
    private void Update()
    {
        // Bục di chuyển còn nguyên thì dao động ngang theo hình sin quanh baseX
        if (Kind == PlatformKind.Moving && !IsBroken)
        {
            var currentPosition = transform.position;
            currentPosition.x = baseX + Mathf.Sin(Time.time * moveSpeed + movePhase) * moveRange;
            transform.position = currentPosition;
        }
    }

    /// <summary>Mèo đang rơi từ trên xuống và chạm mặt bục này?</summary>
    public bool TryLand(float previousFeetY, float currentFeetY, float playerX, float feetHalfWidth)
    {
        // Bục đã vỡ thì không còn đỡ được mèo
        if (IsBroken) return false;
        float surfaceTopY = SurfaceY;
        // Mèo chưa từng ở trên mặt bục ở frame trước (previousFeetY thấp hơn mặt bục) hoặc chân vẫn ở trên mặt bục thì chưa tính là đáp xuống
        if (previousFeetY < surfaceTopY - 0.12f || currentFeetY > surfaceTopY) return false;
        // Kiểm tra theo chiều ngang: chân mèo nằm trong phạm vi bục
        return Mathf.Abs(playerX - transform.position.x) <= HalfWidth + feetHalfWidth;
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
        float elapsed = 0f, duration = 0.8f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            // Bục rơi xuống nhanh dần (tốc độ 4 + elapsed*8)
            transform.position += Vector3.down * (4f + elapsed * 8f) * Time.deltaTime;
            // Xoay bục quanh trục Z 90 độ mỗi giây
            transform.Rotate(0f, 0f, 90f * Time.deltaTime);
            // Độ trong suốt giảm dần từ 1 về 0 theo thời gian
            var fadeColor = new Color(1f, 1f, 1f, Mathf.Clamp01(1f - elapsed / duration));
            // Áp màu mờ dần cho tất cả các đoạn sprite
            for (int i = 0; i < segmentRenderers.Length; i++) segmentRenderers[i].color = fadeColor;
            // yield return null: tạm dừng đến frame kế tiếp rồi chạy tiếp vòng lặp
            yield return null;
        }
        // Hết hiệu ứng thì hủy bục
        Destroy(gameObject);
    }

    // Coroutine hiệu ứng lò xo: bục bị dẹt theo chiều cao (scale Y) rồi phục hồi lại kích thước cũ.
    private IEnumerator Squash(float minScaleY)
    {
        float elapsed = 0f, duration = 0.28f;
        while (elapsed < duration)
        {
            // progress là tiến độ hiệu ứng từ 0 đến 1
            elapsed += Time.deltaTime;
            float progress = elapsed / duration;
            // 30% đầu: ép chiều cao từ 1 xuống minScaleY; 70% sau: bật lại từ minScaleY lên 1 (Lerp nội suy tuyến tính)
            float scaleY = progress < 0.3f ? Mathf.Lerp(1f, minScaleY, progress / 0.3f) : Mathf.Lerp(minScaleY, 1f, (progress - 0.3f) / 0.7f);
            transform.localScale = new Vector3(1f, scaleY, 1f);
            yield return null;
        }
        // Trả về kích thước ban đầu để tránh sai lệch do làm tròn
        transform.localScale = Vector3.one;
    }
}
