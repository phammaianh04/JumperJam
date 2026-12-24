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
    public static PlayerController Instance { get; private set; } // bản duy nhất (Singleton) để script khác gọi tới mèo

    public int Hearts { get; private set; }                       // số tim (máu) hiện tại của mèo
    public bool IsDead { get; private set; }                      // true = mèo đã chết
    // Trả về true khi hiệu ứng nam châm đang còn thời gian.
    public bool MagnetActive { get { return magnetTimer > 0f; } }
    // Trả về số giây còn lại của hiệu ứng nam châm.
    public float MagnetRemaining { get { return magnetTimer; } }
    /// <summary>Độ cao (y của chân) lớn nhất từng đạt.</summary>
    public float MaxY { get; private set; }
    // Trả về tọa độ Y của chân nhân vật (vị trí trừ độ lệch chân).
    public float FeetY { get { return transform.position.y - feetOffset; } }

    public event Action<int> HeartsChanged;                       // sự kiện bắn ra mỗi khi số tim thay đổi (để HUD cập nhật)

    // ----- Điều khiển (GameManager gán) -----
    public bool UseTilt = true;                                   // bật/tắt điều khiển bằng nghiêng điện thoại
    public bool InvertTilt;                                       // đảo chiều nghiêng trái/phải nếu bị ngược
    public float TiltSensitivity = 2.5f;                          // độ nhạy khi nghiêng điện thoại

    private GameSprites sprites;                                  // kho hình ảnh các trạng thái của mèo (đứng, nhảy, rơi, chạy, đau)
    private SpriteRenderer spriteRenderer;                        // component vẽ hình chú mèo
    private Camera mainCamera;                                    // camera chính dùng để kiểm tra mèo có rơi khỏi đáy màn hình không
    private float halfScreenWidth, feetOffset, feetHalfWidth;     // nửa rộng màn hình, khoảng cách tâm->chân, nửa bề rộng bàn chân
    private Vector3 bodySize;                                     // kích thước hộp va chạm thân mèo (dùng nhặt đồ & đụng quái)

    private float velocityX, velocityY;                           // vận tốc di chuyển ngang (X) và dọc (Y) hiện tại
    private float invulnerableTimer, magnetTimer, iceTimer, runTimer, hurtTimer, squashAmount; // bộ đếm bất tử, nam châm, trượt băng, chạy, bị thương và độ co giãn khi đáp
    private bool facingRight = true, frozen;                      // đang quay mặt sang phải hay trái; frozen = đóng băng khi thắng màn
    private float tiltNeutral;                                    // góc nghiêng chuẩn ban đầu làm mốc cân bằng
    private bool tiltCalibrated;                                  // cờ đánh dấu đã lấy mốc cân bằng góc nghiêng chưa

    /// <summary>Tạo mèo đứng trên mặt bục xuất phát (surfaceY).</summary>
    public static PlayerController Create(GameSprites gameSprites, float startX, float surfaceY, float screenHalfWidth)
    {
        var playerObject = new GameObject("Player");
        var player = playerObject.AddComponent<PlayerController>();
        player.Setup(gameSprites, startX, surfaceY, screenHalfWidth);
        return player;
    }

    // Thiết lập nhân vật sau khi tạo: gắn sprite, tính kích thước thân/chân, đặt vị trí xuất phát và ghi nhớ nửa bề rộng màn hình.
    private void Setup(GameSprites gameSprites, float startX, float surfaceY, float screenHalfWidth)
    {
        // Lưu singleton để nơi khác truy cập qua PlayerController.Instance
        Instance = this;
        sprites = gameSprites;
        // Lấy camera chính để kiểm tra rơi khỏi màn hình
        mainCamera = Camera.main;
        halfScreenWidth = screenHalfWidth;

        // Thêm SpriteRenderer để vẽ nhân vật
        spriteRenderer = gameObject.AddComponent<SpriteRenderer>();
        // Dùng sprite đứng yên làm hình ban đầu; sortingOrder = 10 để vẽ đè lên bục
        spriteRenderer.sprite = sprites.idle;
        spriteRenderer.sortingOrder = 10;

        // Lấy kích thước sprite để tính vùng va chạm (không dùng Collider)
        var spriteBounds = sprites.idle.bounds;
        // feetOffset: khoảng cách từ tâm sprite xuống chân (92% nửa chiều cao)
        feetOffset = spriteBounds.extents.y * 0.92f;
        // feetHalfWidth: nửa bề rộng vùng chân dùng để đáp bục (55% nửa bề rộng sprite)
        feetHalfWidth = spriteBounds.extents.x * 0.55f;
        // bodySize: hộp thân dùng nhặt vật phẩm và va chạm kẻ thù, nhỏ hơn sprite cho dễ chơi
        bodySize = new Vector3(spriteBounds.size.x * 0.62f, spriteBounds.size.y * 0.8f, 10f);

        // Đặt mèo sao cho chân nằm đúng trên mặt bục xuất phát
        transform.position = new Vector3(startX, surfaceY + feetOffset, 0f);
        // MaxY ban đầu = độ cao mặt bục xuất phát
        MaxY = surfaceY;
        // Bắt đầu với đủ tim
        Hearts = GameConfig.MaxHearts;
        velocityY = GameConfig.JumpVelocity;      // bắt đầu bằng 1 cú nảy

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
        // Giới hạn deltaTime tối đa 0.033s(tg dg mức tối thiểu 30 FPS)để khung hình bị giật lag không làm nhân vật xuyên qua bục
        float deltaTime = Mathf.Min(Time.deltaTime, 0.033f);
        // deltaTime = 0 hoặc nhân vật đã bị đóng băng thì bỏ qua cả khung hình
        if (deltaTime <= 0f || frozen) return;

        // Nhân vật đã chết: chỉ rơi tự do (DeadStep) rồi thoát
        if (IsDead) { DeadStep(deltaTime); return; }

        // ----- Ngang -----
        // Đọc hướng điều khiển (-1..1) rồi đổi ra tốc độ ngang mong muốn
        float moveAxis = ReadAxis();
        float targetSpeedX = moveAxis * GameConfig.MoveSpeed;
        // Đang trượt băng thì gia tốc nhỏ, nên đổi hướng chậm hơn
        float acceleration = iceTimer > 0f ? GameConfig.IceAccel : GameConfig.MoveAccel;
        // MoveTowards: đưa velocityX tiến dần tới targetSpeedX, mỗi khung tối đa acceleration × deltaTime (tạo quán tính)
        velocityX = Mathf.MoveTowards(velocityX, targetSpeedX, acceleration * deltaTime);

        // ----- Dọc -----
        // Lưu độ cao chân trước khi di chuyển để CheckLanding biết chân vừa đi qua mặt bục nào
        float previousFeetY = FeetY;
        // Trọng lực (số âm) làm vận tốc dọc giảm dần theo thời gian
        velocityY += GameConfig.Gravity * deltaTime;
        // Vị trí mới = vị trí cũ + vận tốc × deltaTime
        var currentPosition = transform.position;
        currentPosition.x += velocityX * deltaTime;
        currentPosition.y += velocityY * deltaTime;

        // Đi xuyên mép màn hình
        // Mép = nửa bề rộng màn hình + 0.3; ra khỏi mép này thì xuất hiện ở phía đối diện
        float screenEdgeX = halfScreenWidth + 0.3f;
        if (currentPosition.x > screenEdgeX) currentPosition.x = -screenEdgeX;
        else if (currentPosition.x < -screenEdgeX) currentPosition.x = screenEdgeX;
        transform.position = currentPosition;

        // ----- Va chạm -----
        // Chỉ xét đáp bục khi đang rơi xuống (velocityY <= 0); đang bay lên thì đi xuyên qua bục
        if (velocityY <= 0f) CheckLanding(previousFeetY);
        // Kiểm tra nhặt vật phẩm
        CheckPickups();
        // Kiểm tra va chạm kẻ thù
        CheckEnemies();

        // Cập nhật độ cao lớn nhất từng đạt
        MaxY = Mathf.Max(MaxY, FeetY);

        // Rơi khỏi màn hình = thua
        // Chân thấp hơn đáy camera 0.5 unit thì coi là đã rơi khỏi màn hình
        if (mainCamera != null && FeetY < mainCamera.transform.position.y - mainCamera.orthographicSize - 0.5f)
            Die(true);

        // ----- Bộ đếm -----
        // Mỗi bộ đếm thời gian còn dương thì trừ dần theo deltaTime
        if (invulnerableTimer > 0f) invulnerableTimer -= deltaTime;
        if (magnetTimer > 0f) magnetTimer -= deltaTime;
        if (iceTimer > 0f) iceTimer -= deltaTime;
        if (runTimer > 0f) runTimer -= deltaTime;
        if (hurtTimer > 0f) hurtTimer -= deltaTime;

        // Cuối cùng cập nhật hình ảnh nhân vật
        UpdateVisual(deltaTime);
    }

    // ====================== Điều khiển ======================
        // Đọc điều khiển ngang (bàn phím/nghiêng điện thoại), trả về giá trị từ -1 (trái) đến 1 (phải).
        private float ReadAxis()
    {
        // horizontalInput = tổng hướng điều khiển từ mọi nguồn (bàn phím, chạm, chuột, nghiêng)
        float horizontalInput = 0f;
#if ENABLE_INPUT_SYSTEM
        // Input System mới - bàn phím: ← hoặc A trừ 1, → hoặc D cộng 1
        var keyboard = Keyboard.current;
        if (keyboard != null)
        {
            if (keyboard.leftArrowKey.isPressed || keyboard.aKey.isPressed) horizontalInput -= 1f;
            if (keyboard.rightArrowKey.isPressed || keyboard.dKey.isPressed) horizontalInput += 1f;
        }

        // Cảm ứng: chạm nửa trái màn hình thì đi trái, nửa phải thì đi phải
        bool isTouching = false;
        var touchscreen = Touchscreen.current;
        if (touchscreen != null)
        {
            var touches = touchscreen.touches;
            for (int i = 0; i < touches.Count; i++)
            {
                // Bỏ qua ngón tay không còn đang chạm
                if (!touches[i].press.isPressed) continue;
                // Vị trí điểm chạm trên màn hình (pixel)
                Vector2 touchPosition = touches[i].position.ReadValue();
                if (touchPosition.y > Screen.height * 0.88f) continue;          // vùng nút Pause
                isTouching = true;
                // Toán tử ?: nửa trái màn hình = -1, nửa phải = +1; nhiều ngón thì cộng dồn
                horizontalInput += touchPosition.x < Screen.width * 0.5f ? -1f : 1f;
            }
        }

        // Chuột (để thử trên máy tính): chỉ dùng khi không có chạm cảm ứng
        var mouse = Mouse.current;
        if (!isTouching && mouse != null && mouse.leftButton.isPressed)
        {
            Vector2 mousePosition = mouse.position.ReadValue();
            // Bấm chuột ngoài vùng nút Pause thì đi trái/phải theo vị trí chuột
            if (mousePosition.y <= Screen.height * 0.88f) horizontalInput += mousePosition.x < Screen.width * 0.5f ? -1f : 1f;
        }

        // Nghiêng: chỉ dùng khi bật trong Cài đặt và KHÔNG đang chạm màn hình
        if (UseTilt && SaveManager.Instance.Data.tiltEnabled && !isTouching && Accelerometer.current != null)
        {
            // Đọc gia tốc kế; thành phần x phản ánh độ nghiêng trái/phải
            Vector3 accelerationValue = Accelerometer.current.acceleration.ReadValue();
            // accelerationMagnitude: độ lớn vector gia tốc, dùng để chuẩn hóa
            float accelerationMagnitude = accelerationValue.magnitude;
            // Chỉ xử lý khi cảm biến có dữ liệu (tránh chia cho 0)
            if (accelerationMagnitude > 0.01f)
            {
                float normalizedTiltX = accelerationValue.x / accelerationMagnitude;              // -1..1, không phụ thuộc đơn vị (m/s² hay g)
                // Lần đầu đọc thì lấy tư thế hiện tại làm vị trí cân bằng (hiệu chuẩn)
                if (!tiltCalibrated) { tiltNeutral = normalizedTiltX; tiltCalibrated = true; }
                // Độ nghiêng so với vị trí cân bằng, nhân với độ nhạy
                float tiltValue = (normalizedTiltX - tiltNeutral) * TiltSensitivity;
                // Đảo chiều nếu bật InvertTilt
                if (InvertTilt) tiltValue = -tiltValue;
                // Vùng chết 0.12: nghiêng nhẹ thì bỏ qua; Clamp giới hạn đóng góp trong -1..1
                if (Mathf.Abs(tiltValue) > 0.12f) horizontalInput += Mathf.Clamp(tiltValue, -1f, 1f);
            }
        }
#elif ENABLE_LEGACY_INPUT_MANAGER
        // Input cũ - bàn phím: ← hoặc A trừ 1, → hoặc D cộng 1
        if (Input.GetKey(KeyCode.LeftArrow) || Input.GetKey(KeyCode.A)) horizontalInput -= 1f;
        if (Input.GetKey(KeyCode.RightArrow) || Input.GetKey(KeyCode.D)) horizontalInput += 1f;
        // Cảm ứng (Input cũ) giống bên trên: nửa trái = -1, nửa phải = +1, bỏ qua vùng nút Pause
        if (Input.touchCount > 0)
        {
            for (int i = 0; i < Input.touchCount; i++)
            {
                Vector2 touchPosition = Input.GetTouch(i).position;
                if (touchPosition.y > Screen.height * 0.88f) continue;
                horizontalInput += touchPosition.x < Screen.width * 0.5f ? -1f : 1f;
            }
        }
#endif
        // Giới hạn kết quả trong -1..1 vì nhiều nguồn cộng lại có thể vượt quá
        return Mathf.Clamp(horizontalInput, -1f, 1f);
    }
    
    // ====================== Va chạm ======================
    // Kiểm tra chân nhân vật có rơi xuống chạm bục không; nếu có thì nảy lên theo loại bục.
    private void CheckLanding(float previousFeetY)
    {
        // Lấy thế giới để duyệt danh sách bục
        var world = GameManager.Instance.World;
        // currentFeetY = độ cao chân hiện tại, currentX = vị trí ngang hiện tại
        float currentFeetY = FeetY, currentX = transform.position.x;
        // Duyệt từng bục trong thế giới
        for (int i = 0; i < world.Platforms.Count; i++)
        {
            var platform = world.Platforms[i];
            if (platform == null) continue;
            // TryLand: kiểm tra chân vừa đi từ trên xuống qua mặt bục (so previousFeetY với currentFeetY) và nằm trong bề ngang bục; không đáp được thì xét bục kế
            if (!platform.TryLand(previousFeetY, currentFeetY, currentX, feetHalfWidth)) continue;

            // Đáp thành công: đặt chân sát mặt bục
            var currentPosition = transform.position;
            currentPosition.y = platform.SurfaceY + feetOffset;
            transform.position = currentPosition;

            // OnLanded xử lý hiệu ứng riêng của bục và trả về vận tốc nảy (lò xo nảy cao hơn)
            velocityY = platform.OnLanded(this);
            // Thời gian hiển thị sprite chạy sau khi đáp
            runTimer = 0.18f;
            // squashAmount: độ co giãn khi đáp, bục lò xo co mạnh hơn
            squashAmount = platform.Kind == PlatformKind.Spring ? 1.6f : 1f;
            // Đã đáp một bục thì dừng, không xét các bục còn lại
            break;
        }
    }

    // Kiểm tra hộp thân nhân vật có chạm vật phẩm nào không và nhặt chúng.
    private void CheckPickups()
    {
        var items = GameManager.Instance.World.Items;
        // Hộp thân nhân vật dùng để kiểm tra chạm
        var playerBounds = new Bounds(transform.position, bodySize);
        // Duyệt mọi vật phẩm trong thế giới
        for (int i = 0; i < items.Count; i++)
        {
            var pickupItem = items[i];
            if (pickupItem == null) continue;
            // Hộp thân chồng lên hộp vật phẩm thì nhặt
            if (playerBounds.Intersects(pickupItem.Box)) ApplyPickup(pickupItem);
        }
    }

    // Áp dụng hiệu ứng của vật phẩm vừa nhặt (cộng điểm, hồi tim, nam châm, thuốc...).
    private void ApplyPickup(Pickup pickupItem)
    {
        var gameManager = GameManager.Instance;
        // Mỗi loại vật phẩm có hiệu ứng riêng
        switch (pickupItem.Kind)
        {
            case ItemKind.Coin:
                AudioManager.Play("coin", 0.05f);
                gameManager.AddCoin();
                break;
            case ItemKind.Star:
                AudioManager.Play("star");
                gameManager.AddBonus(GameConfig.StarScore, "+" + GameConfig.StarScore + " ĐIỂM!");
                break;
            case ItemKind.Heart:
                AudioManager.Play("heart");
                // Chưa đầy tim thì hồi 1 tim, đầy rồi thì thưởng điểm
                if (Hearts < GameConfig.MaxHearts) SetHearts(Hearts + 1);
                else gameManager.AddBonus(GameConfig.FullHeartScore, "+" + GameConfig.FullHeartScore);
                break;
            case ItemKind.Diamond:
                AudioManager.Play("diamond");
                gameManager.AddBonus(GameConfig.DiamondScore, "KIM CƯƠNG +" + GameConfig.DiamondScore);
                break;
            case ItemKind.Magnet:
                AudioManager.Play("magnet");
                // Bật bộ đếm thời gian nam châm
                magnetTimer = GameConfig.MagnetDuration;
                gameManager.Toast("NAM CHÂM!");
                break;
            case ItemKind.Potion:
                AudioManager.Play("potion");
                SetHearts(GameConfig.MaxHearts);
                gameManager.Toast("HỒI ĐẦY TIM!");
                break;
        }
        // Báo cho vật phẩm biết đã được nhặt (để nó biến mất)
        pickupItem.Collect();
    }

    // Kiểm tra va chạm với kẻ thù: nhảy lên đầu thì tiêu diệt, chạm vào cạnh khác thì bị mất tim.
    private void CheckEnemies()
    {
        var enemies = GameManager.Instance.World.Enemies;
        // Hộp thân nhân vật dùng để kiểm tra va chạm
        var playerBounds = new Bounds(transform.position, bodySize);
        // Duyệt từng kẻ thù trong thế giới
        for (int i = 0; i < enemies.Count; i++)
        {
            var enemy = enemies[i];
            // Bỏ qua kẻ thù đã null hoặc đã chết
            if (enemy == null || enemy.IsDead) continue;

            // Mây sấm không va chạm bằng thân mà gây sát thương bằng tia sét
            if (enemy.Kind == EnemyKind.StormCloud)
            {
                if (enemy.LightningHits(playerBounds)) TakeDamage();
                continue;
            }

            // Không chạm thân kẻ thù này thì xét kẻ thù kế tiếp
            if (!playerBounds.Intersects(enemy.Body)) continue;

            // Đạp được khi: kẻ thù cho phép đạp, nhân vật đang rơi xuống và chân cao hơn tâm kẻ thù
            bool isStomping = enemy.Stompable && velocityY < 0f && FeetY > enemy.Body.center.y;
            // Đạp trúng: diệt kẻ thù, nảy lên và cộng điểm
            if (isStomping)
            {
                enemy.Kill();
                velocityY = GameConfig.StompVelocity;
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
    private void SetHearts(int heartCount)
    {
        // Clamp giữ số tim trong khoảng 0..tối đa
        Hearts = Mathf.Clamp(heartCount, 0, GameConfig.MaxHearts);
        // Báo sự kiện cho các nơi đã đăng ký (HUD...); null nghĩa là chưa ai đăng ký
        if (HeartsChanged != null) HeartsChanged(Hearts);
    }

    // Nhân vật bị thương: trừ 1 tim và bật thời gian bất tử; hết tim thì chết.
    public void TakeDamage()
    {
        // Đã chết hoặc đang bất tử thì không nhận sát thương
        if (IsDead || invulnerableTimer > 0f) return;
        // Trừ 1 tim
        SetHearts(Hearts - 1);
        AudioManager.Play("hurt");
        // Hết tim thì chết
        if (Hearts <= 0) { Die(false); return; }

        // Bật thời gian bất tử và hiệu ứng bị thương
        invulnerableTimer = GameConfig.InvulnerableTime;
        hurtTimer = 0.3f;
        velocityY = Mathf.Max(velocityY, 8f);              // nảy nhẹ để khỏi bị đánh liên tục
    }

    // Cho nhân vật chết; fellOffScreen = true nếu chết do rơi khỏi màn hình.
    public void Die(bool fellOffScreen)
    {
        // Chỉ chết một lần
        if (IsDead) return;
        IsDead = true;
        // Rơi khỏi màn hình thì xóa hết tim
        if (fellOffScreen) SetHearts(0);
        velocityX = 0f;
        // Chết do rơi: velocityY = 0 rồi rơi tiếp; chết do va chạm: nảy lên với vận tốc 10 rồi rơi
        velocityY = fellOffScreen ? 0f : 10f;
        // Bảo đảm sprite đang hiện (không bị tắt do nháy bất tử) và màu bình thường
        spriteRenderer.enabled = true;
        spriteRenderer.color = Color.white;
        // Đổi sang hình bị thương/chết nếu có
        if (sprites.hurt_die != null) spriteRenderer.sprite = sprites.hurt_die;
        AudioManager.Play("die");
        // Báo GameManager để bắt đầu quy trình thua
        GameManager.Instance.OnPlayerDied();
    }

    // Xử lý chuyển động mỗi khung hình khi nhân vật đã chết (deltaTime = thời gian giữa 2 khung hình).
    private void DeadStep(float deltaTime)
    {
        // Chỉ áp dụng trọng lực để nhân vật rơi xuống, không còn điều khiển được
        velocityY += GameConfig.Gravity * deltaTime;
        var currentPosition = transform.position;
        currentPosition.y += velocityY * deltaTime;
        transform.position = currentPosition;
    }

    /// <summary>Dừng nhân vật khi đã về đích (thắng màn).</summary>
    public void Freeze()
    {
        // frozen = true: Update sẽ bỏ qua nhân vật từ giờ
        frozen = true;
        spriteRenderer.enabled = true;
        spriteRenderer.color = Color.white;
        // Đặt lại tỉ lệ bình thường (bỏ hiệu ứng co giãn)
        transform.localScale = Vector3.one;
        if (sprites.idle != null) spriteRenderer.sprite = sprites.idle;
    }

    // Bắt đầu trượt trên bục băng: nhân vật giữ quán tính ngang trong một lúc.
    public void StartIceSlide()
    {
        iceTimer = GameConfig.IceSlideTime;
        velocityX *= 1.4f;                          // trượt thêm một đoạn
    }

    // ====================== Hiển thị ======================
    // Cập nhật hình ảnh nhân vật (lật hướng, nhấp nháy khi bất tử...) mỗi khung hình.
    private void UpdateVisual(float deltaTime)
    {
        // Lật hướng theo chiều velocityX; vùng ±0.2 giữ hướng cũ để không bị đổi liên tục khi gần đứng yên
        if (velocityX > 0.2f) facingRight = true;
        else if (velocityX < -0.2f) facingRight = false;
        spriteRenderer.flipX = !facingRight;               // hình gốc quay mặt sang phải; nếu ngược thì bỏ dấu '!'

        // Chọn sprite theo trạng thái, ưu tiên từ trên xuống: bị thương > bay lên > rơi > chạy > đứng yên
        Sprite currentSprite;
        if (hurtTimer > 0f && sprites.hurt_die != null) currentSprite = sprites.hurt_die;
        else if (velocityY > 0.5f) currentSprite = sprites.jump;
        else if (velocityY < -0.5f) currentSprite = sprites.fall;
        else if (runTimer > 0f && Mathf.Abs(velocityX) > 0.5f) currentSprite = sprites.run;
        else currentSprite = sprites.idle;
        // Chỉ gán lại khi sprite thực sự thay đổi
        if (currentSprite != null && spriteRenderer.sprite != currentSprite) spriteRenderer.sprite = currentSprite;

        // Nháy khi bất tử
        // Khi bất tử: bật/tắt hiển thị 12 lần mỗi giây (chia lấy dư 2) tạo hiệu ứng nháy
        spriteRenderer.enabled = invulnerableTimer <= 0f || Mathf.FloorToInt(invulnerableTimer * 12f) % 2 == 0;

        // Co giãn khi đáp bục
        // squashAmount giảm dần về 0 (tốc độ 6 mỗi giây)
        squashAmount = Mathf.MoveTowards(squashAmount, 0f, deltaTime * 6f);
        // Co giãn: rộng ra một chút và thấp xuống một chút theo squashAmount
        transform.localScale = new Vector3(1f + squashAmount * 0.18f, 1f - squashAmount * 0.18f, 1f);
    }
}
