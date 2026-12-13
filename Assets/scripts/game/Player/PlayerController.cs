using System;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Chú mèo Jumper: tự nảy khi chạm bục, đi ngang bằng nghiêng điện thoại / chạm nửa trái-phải / phím ← → A D,
/// đi xuyên mép màn hình, 3 tim, nhặt vật phẩm, đạp kẻ thù. Dùng vật lý tự viết (không cần Rigidbody2D/Collider).
/// </summary>
public class PlayerController : MonoBehaviour
{
    public static PlayerController Instance { get; private set; }

    public int Hearts { get; private set; }
    public bool IsDead { get; private set; }
    // Trả về true khi hiệu ứng nam châm đang còn thời gian.
    public bool MagnetActive { get { return magnetTimer > 0f; } }
    // Trả về số giây còn lại của hiệu ứng nam châm.
    public float MagnetRemaining { get { return magnetTimer; } }
    /// <summary>Độ cao (y của chân) lớn nhất từng đạt.</summary>
    public float MaxY { get; private set; }
    // Trả về tọa độ Y của chân nhân vật (vị trí trừ độ lệch chân).
    public float FeetY { get { return transform.position.y - feetOffset; } }

    public event Action<int> HeartsChanged;

    // ----- Điều khiển (GameManager gán) -----
    public bool UseTilt = true;
    public bool InvertTilt;
    public float TiltSensitivity = 2.5f;

    private GameSprites spr;
    private SpriteRenderer sr;
    private Camera cam;
    private float halfScreenW, feetOffset, feetHalfW;
    private Vector3 bodySize;

    private float vx, vy;
    private float invul, magnetTimer, iceTimer, runTimer, hurtTimer, squash;
    private bool facingRight = true, frozen;
    private float tiltNeutral;
    private bool tiltCalibrated;

    /// <summary>Tạo mèo đứng trên mặt bục xuất phát (surfaceY).</summary>
    public static PlayerController Create(GameSprites sprites, float x, float surfaceY, float halfScreenW)
    {
        var go = new GameObject("Player");
        var p = go.AddComponent<PlayerController>();
        p.Setup(sprites, x, surfaceY, halfScreenW);
        return p;
    }

    // Thiết lập nhân vật sau khi tạo: gắn sprite, tính kích thước thân/chân, đặt vị trí xuất phát và ghi nhớ nửa bề rộng màn hình.
    private void Setup(GameSprites sprites, float x, float surfaceY, float halfW)
    {
        // Lưu singleton để nơi khác truy cập qua PlayerController.Instance
        Instance = this;
        spr = sprites;
        // Lấy camera chính để kiểm tra rơi khỏi màn hình
        cam = Camera.main;
        halfScreenW = halfW;

        // Thêm SpriteRenderer để vẽ nhân vật
        sr = gameObject.AddComponent<SpriteRenderer>();
        // Dùng sprite đứng yên làm hình ban đầu; sortingOrder = 10 để vẽ đè lên bục
        sr.sprite = spr.idle;
        sr.sortingOrder = 10;

        // Lấy kích thước sprite để tính vùng va chạm (không dùng Collider)
        var b = spr.idle.bounds;
        // feetOffset: khoảng cách từ tâm sprite xuống chân (92% nửa chiều cao)
        feetOffset = b.extents.y * 0.92f;
        // feetHalfW: nửa bề rộng vùng chân dùng để đáp bục (55% nửa bề rộng sprite)
        feetHalfW = b.extents.x * 0.55f;
        // bodySize: hộp thân dùng nhặt vật phẩm và va chạm kẻ thù, nhỏ hơn sprite cho dễ chơi
        bodySize = new Vector3(b.size.x * 0.62f, b.size.y * 0.8f, 10f);

        // Đặt mèo sao cho chân nằm đúng trên mặt bục xuất phát
        transform.position = new Vector3(x, surfaceY + feetOffset, 0f);
        // MaxY ban đầu = độ cao mặt bục xuất phát
        MaxY = surfaceY;
        // Bắt đầu với đủ tim
        Hearts = GameConfig.MaxHearts;
        vy = GameConfig.JumpVelocity;      // bắt đầu bằng 1 cú nảy

#if ENABLE_INPUT_SYSTEM
        // Input System mới: nếu có cảm biến gia tốc mà chưa bật thì bật lên để dùng điều khiển nghiêng
        if (Accelerometer.current != null && !Accelerometer.current.enabled)
            InputSystem.EnableDevice(Accelerometer.current);
#endif
    }

    // Unity tự gọi khi object bị hủy: bỏ Instance nếu đang trỏ tới object này.
    private void OnDestroy() { if (Instance == this) Instance = null; }

    // ====================== Vòng lặp ======================
    // Unity tự gọi mỗi khung hình: đọc điều khiển, áp dụng vật lý, kiểm tra va chạm và cập nhật hình ảnh.
    private void Update()
    {
        // Giới hạn dt tối đa 0.033s(tg dg mức tối thiểu 30 FPS)để khung hình bị giật lag không làm nhân vật xuyên qua bục
        float dt = Mathf.Min(Time.deltaTime, 0.033f);
        // dt = 0 hoặc nhân vật đã bị đóng băng thì bỏ qua cả khung hình
        if (dt <= 0f || frozen) return;

        // Nhân vật đã chết: chỉ rơi tự do (DeadStep) rồi thoát
        if (IsDead) { DeadStep(dt); return; }

        // ----- Ngang -----
        // Đọc hướng điều khiển (-1..1) rồi đổi ra tốc độ ngang mong muốn
        float axis = ReadAxis();
        float target = axis * GameConfig.MoveSpeed;
        // Đang trượt băng thì gia tốc nhỏ, nên đổi hướng chậm hơn
        float accel = iceTimer > 0f ? GameConfig.IceAccel : GameConfig.MoveAccel;
        // MoveTowards: đưa vx tiến dần tới target, mỗi khung tối đa accel × dt (tạo quán tính)
        vx = Mathf.MoveTowards(vx, target, accel * dt);

        // ----- Dọc -----
        // Lưu độ cao chân trước khi di chuyển để CheckLanding biết chân vừa đi qua mặt bục nào
        float prevFeet = FeetY;
        // Trọng lực (số âm) làm vận tốc dọc giảm dần theo thời gian
        vy += GameConfig.Gravity * dt;
        // Vị trí mới = vị trí cũ + vận tốc × dt
        var pos = transform.position;
        pos.x += vx * dt;
        pos.y += vy * dt;

        // Đi xuyên mép màn hình
        // Mép = nửa bề rộng màn hình + 0.3; ra khỏi mép này thì xuất hiện ở phía đối diện
        float edge = halfScreenW + 0.3f;
        if (pos.x > edge) pos.x = -edge;
        else if (pos.x < -edge) pos.x = edge;
        transform.position = pos;

        // ----- Va chạm -----
        // Chỉ xét đáp bục khi đang rơi xuống (vy <= 0); đang bay lên thì đi xuyên qua bục
        if (vy <= 0f) CheckLanding(prevFeet);
        // Kiểm tra nhặt vật phẩm
        CheckPickups();
        // Kiểm tra va chạm kẻ thù
        CheckEnemies();

        // Cập nhật độ cao lớn nhất từng đạt
        MaxY = Mathf.Max(MaxY, FeetY);

        // Rơi khỏi màn hình = thua
        // Chân thấp hơn đáy camera 0.5 unit thì coi là đã rơi khỏi màn hình
        if (cam != null && FeetY < cam.transform.position.y - cam.orthographicSize - 0.5f)
            Die(true);

        // ----- Bộ đếm -----
        // Mỗi bộ đếm thời gian còn dương thì trừ dần theo dt
        if (invul > 0f) invul -= dt;
        if (magnetTimer > 0f) magnetTimer -= dt;
        if (iceTimer > 0f) iceTimer -= dt;
        if (runTimer > 0f) runTimer -= dt;
        if (hurtTimer > 0f) hurtTimer -= dt;

        // Cuối cùng cập nhật hình ảnh nhân vật
        UpdateVisual(dt);
    }

    // ====================== Điều khiển ======================
        // Đọc điều khiển ngang (bàn phím/nghiêng điện thoại), trả về giá trị từ -1 (trái) đến 1 (phải).
        private float ReadAxis()
    {
        // a = tổng hướng điều khiển từ mọi nguồn (bàn phím, chạm, chuột, nghiêng)
        float a = 0f;
#if ENABLE_INPUT_SYSTEM
        // Input System mới - bàn phím: ← hoặc A trừ 1, → hoặc D cộng 1
        var kb = Keyboard.current;
        if (kb != null)
        {
            if (kb.leftArrowKey.isPressed || kb.aKey.isPressed) a -= 1f;
            if (kb.rightArrowKey.isPressed || kb.dKey.isPressed) a += 1f;
        }

        // Cảm ứng: chạm nửa trái màn hình thì đi trái, nửa phải thì đi phải
        bool touched = false;
        var ts = Touchscreen.current;
        if (ts != null)
        {
            var touches = ts.touches;
            for (int i = 0; i < touches.Count; i++)
            {
                // Bỏ qua ngón tay không còn đang chạm
                if (!touches[i].press.isPressed) continue;
                // Vị trí điểm chạm trên màn hình (pixel)
                Vector2 p = touches[i].position.ReadValue();
                if (p.y > Screen.height * 0.88f) continue;          // vùng nút Pause
                touched = true;
                // Toán tử ?: nửa trái màn hình = -1, nửa phải = +1; nhiều ngón thì cộng dồn
                a += p.x < Screen.width * 0.5f ? -1f : 1f;
            }
        }

        // Chuột (để thử trên máy tính): chỉ dùng khi không có chạm cảm ứng
        var mouse = Mouse.current;
        if (!touched && mouse != null && mouse.leftButton.isPressed)
        {
            Vector2 p = mouse.position.ReadValue();
            // Bấm chuột ngoài vùng nút Pause thì đi trái/phải theo vị trí chuột
            if (p.y <= Screen.height * 0.88f) a += p.x < Screen.width * 0.5f ? -1f : 1f;
        }

        // Nghiêng: chỉ dùng khi bật trong Cài đặt và KHÔNG đang chạm màn hình
        if (UseTilt && SaveManager.Instance.Data.tiltEnabled && !touched && Accelerometer.current != null)
        {
            // Đọc gia tốc kế; thành phần x phản ánh độ nghiêng trái/phải
            Vector3 acc = Accelerometer.current.acceleration.ReadValue();
            // mag: độ lớn vector gia tốc, dùng để chuẩn hóa
            float mag = acc.magnitude;
            // Chỉ xử lý khi cảm biến có dữ liệu (tránh chia cho 0)
            if (mag > 0.01f)
            {
                float raw = acc.x / mag;              // -1..1, không phụ thuộc đơn vị (m/s² hay g)
                // Lần đầu đọc thì lấy tư thế hiện tại làm vị trí cân bằng (hiệu chuẩn)
                if (!tiltCalibrated) { tiltNeutral = raw; tiltCalibrated = true; }
                // Độ nghiêng so với vị trí cân bằng, nhân với độ nhạy
                float tilt = (raw - tiltNeutral) * TiltSensitivity;
                // Đảo chiều nếu bật InvertTilt
                if (InvertTilt) tilt = -tilt;
                // Vùng chết 0.12: nghiêng nhẹ thì bỏ qua; Clamp giới hạn đóng góp trong -1..1
                if (Mathf.Abs(tilt) > 0.12f) a += Mathf.Clamp(tilt, -1f, 1f);
            }
        }
#elif ENABLE_LEGACY_INPUT_MANAGER
        // Input cũ - bàn phím: ← hoặc A trừ 1, → hoặc D cộng 1
        if (Input.GetKey(KeyCode.LeftArrow) || Input.GetKey(KeyCode.A)) a -= 1f;
        if (Input.GetKey(KeyCode.RightArrow) || Input.GetKey(KeyCode.D)) a += 1f;
        // Cảm ứng (Input cũ) giống bên trên: nửa trái = -1, nửa phải = +1, bỏ qua vùng nút Pause
        if (Input.touchCount > 0)
        {
            for (int i = 0; i < Input.touchCount; i++)
            {
                Vector2 p = Input.GetTouch(i).position;
                if (p.y > Screen.height * 0.88f) continue;
                a += p.x < Screen.width * 0.5f ? -1f : 1f;
            }
        }
#endif
        // Giới hạn kết quả trong -1..1 vì nhiều nguồn cộng lại có thể vượt quá
        return Mathf.Clamp(a, -1f, 1f);
    }
    
    // ====================== Va chạm ======================
    // Kiểm tra chân nhân vật có rơi xuống chạm bục không; nếu có thì nảy lên theo loại bục.
    private void CheckLanding(float prevFeet)
    {
        // Lấy thế giới để duyệt danh sách bục
        var world = GameManager.Instance.World;
        // feet = độ cao chân hiện tại, x = vị trí ngang hiện tại
        float feet = FeetY, x = transform.position.x;
        // Duyệt từng bục trong thế giới
        for (int i = 0; i < world.Platforms.Count; i++)
        {
            var pl = world.Platforms[i];
            if (pl == null) continue;
            // TryLand: kiểm tra chân vừa đi từ trên xuống qua mặt bục (so prevFeet với feet) và nằm trong bề ngang bục; không đáp được thì xét bục kế
            if (!pl.TryLand(prevFeet, feet, x, feetHalfW)) continue;

            // Đáp thành công: đặt chân sát mặt bục
            var pos = transform.position;
            pos.y = pl.SurfaceY + feetOffset;
            transform.position = pos;

            // OnLanded xử lý hiệu ứng riêng của bục và trả về vận tốc nảy (lò xo nảy cao hơn)
            vy = pl.OnLanded(this);
            // Thời gian hiển thị sprite chạy sau khi đáp
            runTimer = 0.18f;
            // squash: độ co giãn khi đáp, bục lò xo co mạnh hơn
            squash = pl.Kind == PlatformKind.Spring ? 1.6f : 1f;
            // Đã đáp một bục thì dừng, không xét các bục còn lại
            break;
        }
    }

    // Kiểm tra hộp thân nhân vật có chạm vật phẩm nào không và nhặt chúng.
    private void CheckPickups()
    {
        var items = GameManager.Instance.World.Items;
        // Hộp thân nhân vật dùng để kiểm tra chạm
        var box = new Bounds(transform.position, bodySize);
        // Duyệt mọi vật phẩm trong thế giới
        for (int i = 0; i < items.Count; i++)
        {
            var it = items[i];
            if (it == null) continue;
            // Hộp thân chồng lên hộp vật phẩm thì nhặt
            if (box.Intersects(it.Box)) ApplyPickup(it);
        }
    }

    // Áp dụng hiệu ứng của vật phẩm vừa nhặt (cộng điểm, hồi tim, nam châm, thuốc...).
    private void ApplyPickup(Pickup it)
    {
        var gm = GameManager.Instance;
        // Mỗi loại vật phẩm có hiệu ứng riêng
        switch (it.Kind)
        {
            case ItemKind.Coin:
                AudioManager.Play("coin", 0.05f);
                gm.AddCoin();
                break;
            case ItemKind.Star:
                AudioManager.Play("star");
                gm.AddBonus(GameConfig.StarScore, "+" + GameConfig.StarScore + " ĐIỂM!");
                break;
            case ItemKind.Heart:
                AudioManager.Play("heart");
                // Chưa đầy tim thì hồi 1 tim, đầy rồi thì thưởng điểm
                if (Hearts < GameConfig.MaxHearts) SetHearts(Hearts + 1);
                else gm.AddBonus(GameConfig.FullHeartScore, "+" + GameConfig.FullHeartScore);
                break;
            case ItemKind.Diamond:
                AudioManager.Play("diamond");
                gm.AddBonus(GameConfig.DiamondScore, "KIM CƯƠNG +" + GameConfig.DiamondScore);
                break;
            case ItemKind.Magnet:
                AudioManager.Play("magnet");
                // Bật bộ đếm thời gian nam châm
                magnetTimer = GameConfig.MagnetDuration;
                gm.Toast("NAM CHÂM!");
                break;
            case ItemKind.Potion:
                AudioManager.Play("potion");
                SetHearts(GameConfig.MaxHearts);
                gm.Toast("HỒI ĐẦY TIM!");
                break;
        }
        // Báo cho vật phẩm biết đã được nhặt (để nó biến mất)
        it.Collect();
    }

    // Kiểm tra va chạm với kẻ thù: nhảy lên đầu thì tiêu diệt, chạm vào cạnh khác thì bị mất tim.
    private void CheckEnemies()
    {
        var enemies = GameManager.Instance.World.Enemies;
        // Hộp thân nhân vật dùng để kiểm tra va chạm
        var box = new Bounds(transform.position, bodySize);
        // Duyệt từng kẻ thù trong thế giới
        for (int i = 0; i < enemies.Count; i++)
        {
            var e = enemies[i];
            // Bỏ qua kẻ thù đã null hoặc đã chết
            if (e == null || e.IsDead) continue;

            // Mây sấm không va chạm bằng thân mà gây sát thương bằng tia sét
            if (e.Kind == EnemyKind.StormCloud)
            {
                if (e.LightningHits(box)) TakeDamage();
                continue;
            }

            // Không chạm thân kẻ thù này thì xét kẻ thù kế tiếp
            if (!box.Intersects(e.Body)) continue;

            // Đạp được khi: kẻ thù cho phép đạp, nhân vật đang rơi xuống và chân cao hơn tâm kẻ thù
            bool stomp = e.Stompable && vy < 0f && FeetY > e.Body.center.y;
            // Đạp trúng: diệt kẻ thù, nảy lên và cộng điểm
            if (stomp)
            {
                e.Kill();
                vy = GameConfig.StompVelocity;
                GameManager.Instance.AddBonus(GameConfig.StompScore, "+" + GameConfig.StompScore);
            }
            else
            {
                // Chạm sai cách (không phải đạp từ trên xuống): mất tim
                TakeDamage();
            }
        }
    }

    // ====================== Tim / chết ======================
    // Đặt số tim hiện tại (giới hạn trong khoảng cho phép) và cập nhật giao diện.
    private void SetHearts(int n)
    {
        // Clamp giữ số tim trong khoảng 0..tối đa
        Hearts = Mathf.Clamp(n, 0, GameConfig.MaxHearts);
        // Báo sự kiện cho các nơi đã đăng ký (HUD...); null nghĩa là chưa ai đăng ký
        if (HeartsChanged != null) HeartsChanged(Hearts);
    }

    // Nhân vật bị thương: trừ 1 tim và bật thời gian bất tử; hết tim thì chết.
    public void TakeDamage()
    {
        // Đã chết hoặc đang bất tử thì không nhận sát thương
        if (IsDead || invul > 0f) return;
        // Trừ 1 tim
        SetHearts(Hearts - 1);
        AudioManager.Play("hurt");
        // Hết tim thì chết
        if (Hearts <= 0) { Die(false); return; }

        // Bật thời gian bất tử và hiệu ứng bị thương
        invul = GameConfig.InvulnerableTime;
        hurtTimer = 0.3f;
        vy = Mathf.Max(vy, 8f);              // nảy nhẹ để khỏi bị đánh liên tục
    }

    // Cho nhân vật chết; fell = true nếu chết do rơi khỏi màn hình.
    public void Die(bool fell)
    {
        // Chỉ chết một lần
        if (IsDead) return;
        IsDead = true;
        // Rơi khỏi màn hình thì xóa hết tim
        if (fell) SetHearts(0);
        vx = 0f;
        // Chết do rơi: vy = 0 rồi rơi tiếp; chết do va chạm: nảy lên với vận tốc 10 rồi rơi
        vy = fell ? 0f : 10f;
        // Bảo đảm sprite đang hiện (không bị tắt do nháy bất tử) và màu bình thường
        sr.enabled = true;
        sr.color = Color.white;
        // Đổi sang hình bị thương/chết nếu có
        if (spr.hurt_die != null) sr.sprite = spr.hurt_die;
        AudioManager.Play("die");
        // Báo GameManager để bắt đầu quy trình thua
        GameManager.Instance.OnPlayerDied();
    }

    // Xử lý chuyển động mỗi khung hình khi nhân vật đã chết (dt = thời gian giữa 2 khung hình).
    private void DeadStep(float dt)
    {
        // Chỉ áp dụng trọng lực để nhân vật rơi xuống, không còn điều khiển được
        vy += GameConfig.Gravity * dt;
        var pos = transform.position;
        pos.y += vy * dt;
        transform.position = pos;
    }

    /// <summary>Dừng nhân vật khi đã về đích (thắng màn).</summary>
    public void Freeze()
    {
        // frozen = true: Update sẽ bỏ qua nhân vật từ giờ
        frozen = true;
        sr.enabled = true;
        sr.color = Color.white;
        // Đặt lại tỉ lệ bình thường (bỏ hiệu ứng co giãn)
        transform.localScale = Vector3.one;
        if (spr.idle != null) sr.sprite = spr.idle;
    }

    // Bắt đầu trượt trên bục băng: nhân vật giữ quán tính ngang trong một lúc.
    public void StartIceSlide()
    {
        iceTimer = GameConfig.IceSlideTime;
        vx *= 1.4f;                          // trượt thêm một đoạn
    }

    // ====================== Hiển thị ======================
    // Cập nhật hình ảnh nhân vật (lật hướng, nhấp nháy khi bất tử...) mỗi khung hình.
    private void UpdateVisual(float dt)
    {
        // Lật hướng theo chiều vx; vùng ±0.2 giữ hướng cũ để không bị đổi liên tục khi gần đứng yên
        if (vx > 0.2f) facingRight = true;
        else if (vx < -0.2f) facingRight = false;
        sr.flipX = !facingRight;               // hình gốc quay mặt sang phải; nếu ngược thì bỏ dấu '!'

        // Chọn sprite theo trạng thái, ưu tiên từ trên xuống: bị thương > bay lên > rơi > chạy > đứng yên
        Sprite s;
        if (hurtTimer > 0f && spr.hurt_die != null) s = spr.hurt_die;
        else if (vy > 0.5f) s = spr.jump;
        else if (vy < -0.5f) s = spr.fall;
        else if (runTimer > 0f && Mathf.Abs(vx) > 0.5f) s = spr.run;
        else s = spr.idle;
        // Chỉ gán lại khi sprite thực sự thay đổi
        if (s != null && sr.sprite != s) sr.sprite = s;

        // Nháy khi bất tử
        // Khi bất tử: bật/tắt hiển thị 12 lần mỗi giây (chia lấy dư 2) tạo hiệu ứng nháy
        sr.enabled = invul <= 0f || Mathf.FloorToInt(invul * 12f) % 2 == 0;

        // Co giãn khi đáp bục
        // squash giảm dần về 0 (tốc độ 6 mỗi giây)
        squash = Mathf.MoveTowards(squash, 0f, dt * 6f);
        // Co giãn: rộng ra một chút và thấp xuống một chút theo squash
        transform.localScale = new Vector3(1f + squash * 0.18f, 1f - squash * 0.18f, 1f);
    }
}
