using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Sinh thế giới theo từng "hàng bục" đi lên. Vô cực: ngẫu nhiên mỗi ván, độ khó tăng theo độ cao.
/// Qua màn: sinh cố định theo số màn (cùng màn = cùng bố cục), độ khó tăng theo màn, dừng ở vạch đích.
/// Luôn có 1 bục chính an toàn trong mỗi hàng và khoảng cách < độ cao nhảy nên màn nào cũng vượt được.
/// </summary>
public class WorldGenerator : MonoBehaviour
{
    public readonly List<Platform> Platforms = new List<Platform>();   // danh sách toàn bộ bục đang có trong màn
    public readonly List<Enemy> Enemies = new List<Enemy>();           // danh sách toàn bộ kẻ thù đang có trong màn
    public readonly List<Pickup> Items = new List<Pickup>();           // danh sách toàn bộ vật phẩm (xu, tim, sao...) đang có

    /// <summary>Mặt bục xuất phát: độ cao 0 m tính từ đây.</summary>
    public float OriginY { get; private set; }
    /// <summary>y của vạch đích (chỉ Qua màn, Vô cực = vô hạn).</summary>
    public float FinishY { get; private set; } = float.PositiveInfinity;
    /// <summary>Tổng số xu đã sinh ra từ đầu màn đến vạch đích (để tính sao).</summary>
    public int CoinsToFinish { get; private set; }

    private GameSprites sprites;                  // kho chứa hình ảnh (sprite) của bục, kẻ thù và vật phẩm
    private GameMode mode;                        // chế độ chơi hiện tại (Endless = Vô cực, Level = Qua màn)
    private int level;                            // số thứ tự màn hiện tại (1..30 khi Qua màn, 0 khi Vô cực)
    private float halfScreenWidth;                // nửa chiều rộng màn hình (tính bằng đơn vị Unity) để giới hạn vị trí sinh
    private float lastY, lastX;                   // tọa độ (y, x) của bục chính vừa sinh gần nhất để tính hàng tiếp theo
    private System.Random randomGenerator;        // bộ sinh số ngẫu nhiên (cố định theo seed khi Qua màn, ngẫu nhiên khi Vô cực)

    private const float SpawnMargin = 7f;     // sinh trước phía trên camera bao nhiêu unit

    private const float SafeStartMeters = 15f;   // 15 m đầu tiên không có kẻ thù

    // Khởi tạo thế giới: lưu cấu hình, tạo bộ random, đặt bục xuất phát và (chế độ Qua màn) vạch đích.
    public void Init(GameSprites gameSprites, GameMode gameMode, int levelNumber, float startSurfaceY, float screenHalfWidth)
    {
        sprites = gameSprites;
        mode = gameMode;
        level = levelNumber;
        halfScreenWidth = screenHalfWidth;

        // Qua màn: seed cố định theo số màn (cùng màn = cùng bố cục); Vô cực: seed theo thời gian nên mỗi ván khác nhau
        randomGenerator = mode == GameMode.Level ? new System.Random(level * 7919 + 13)
                                     : new System.Random(Environment.TickCount);

        // Bước 1: tạo bục xuất phát rộng (2 đoạn) ở giữa
        // Bục xuất phát: rộng, nằm giữa
        var startPlatform = Platform.Create(transform, PlatformKind.Grass, sprites.WideGrassSprite(randomGenerator), 2,
                                    new Vector2(0f, 0f), halfScreenWidth, randomGenerator);
        // Bước 2: tính tâm bục sao cho mặt bục nằm đúng độ cao startSurfaceY
        float centerY = startSurfaceY - (startPlatform.SurfaceY - 0f);        // đặt sao cho mặt bục đúng startSurfaceY
        startPlatform.transform.position = new Vector3(0f, centerY, 0f);
        Platforms.Add(startPlatform);

        // Bước 3: ghi nhớ mốc độ cao gốc và vị trí bục cuối cùng để sinh các hàng tiếp theo
        OriginY = startPlatform.SurfaceY;
        lastY = centerY;
        lastX = 0f;

        // Chỉ chế độ Qua màn mới có vạch đích: đổi chiều cao mục tiêu (mét) sang đơn vị Unity rồi dựng vạch
        if (mode == GameMode.Level)
        {
            FinishY = OriginY + GameConfig.TargetHeight(level) / GameConfig.UnitsToMeters;
            BuildFinishLine();
        }
    }

    // Tạo vạch đích màu vàng nằm ngang tại độ cao FinishY (chỉ dùng ở chế độ Qua màn).
    private void BuildFinishLine()
    {
        var finishLineObject = new GameObject("FinishLine");
        finishLineObject.transform.SetParent(transform, false);
        finishLineObject.transform.position = new Vector3(0f, FinishY, 0f);
        finishLineObject.transform.localScale = new Vector3(halfScreenWidth * 2f + 4f, 0.14f, 1f);
        var spriteRenderer = finishLineObject.AddComponent<SpriteRenderer>();
        spriteRenderer.sprite = GameFx.White;
        spriteRenderer.color = new Color(1f, 0.84f, 0.25f, 0.95f);
        spriteRenderer.sortingOrder = -1;
    }

    /// <summary>Gọi mỗi frame: sinh thêm phía trên, dọn đối tượng đã rơi khỏi màn hình.</summary>
    public void Tick(float cameraY, float cameraHalfHeight)
    {
        // Tính mép trên và mép dưới vùng nhìn thấy của camera
        float cameraTopY = cameraY + cameraHalfHeight;
        float cameraBottomY = cameraY - cameraHalfHeight;

        // Còn thiếu hàng phía trên camera (cộng thêm vùng đệm) và chưa vượt quá vạch đích thì sinh tiếp một hàng
        while (lastY < cameraTopY + SpawnMargin && lastY < FinishY + 4f) SpawnRow();

        // Dọn các đối tượng đã rơi xuống dưới màn hình để tiết kiệm bộ nhớ
        Cleanup(Platforms, cameraBottomY - 3f);
        Cleanup(Enemies, cameraBottomY - 3f);
        Cleanup(Items, cameraBottomY - 3f);
    }

    // Duyệt ngược danh sách, xóa phần tử đã bị hủy hoặc thấp hơn minY (rơi khỏi màn hình) và Destroy object đó.
    private static void Cleanup<T>(List<T> list, float minY) where T : Component
    {
        // Duyệt ngược để RemoveAt không làm lệch chỉ số các phần tử chưa duyệt
        for (int i = list.Count - 1; i >= 0; i--)
        {
            var component = list[i];
            // Object đã bị Unity hủy (null) thì chỉ cần bỏ khỏi danh sách
            if (component == null) { list.RemoveAt(i); continue; }
            // Thấp hơn mốc minY (đã rơi khỏi màn hình) thì hủy object và bỏ khỏi danh sách
            if (component.transform.position.y < minY)
            {
                Destroy(component.gameObject);
                list.RemoveAt(i);
            }
        }
    }

    // ====================== Sinh 1 hàng ======================
    // Sinh một hàng mới phía trên: 1 bục chính an toàn, thêm bục phụ, kẻ thù và vật phẩm theo độ khó.
    private void SpawnRow()
    {
        // Bước 1: đổi độ cao hiện tại sang mét rồi lấy bộ thông số độ khó tương ứng
        float heightMeters = (lastY - OriginY) * GameConfig.UnitsToMeters;
        var difficulty = Difficulty.Get(mode, level, heightMeters);

        // Bước 2: nhảy lên hàng mới cao hơn một khoảng ngẫu nhiên; middleY là độ cao giữa hai hàng, horizontalLimit là giới hạn x để bục không ra ngoài màn hình
        float previousY = lastY;
        float verticalGap = RandUtil.Range(randomGenerator, difficulty.gapMin, difficulty.gapMax);
        lastY += verticalGap;
        float middleY = previousY + verticalGap * 0.5f;
        float horizontalLimit = halfScreenWidth - 0.75f;

        // ----- Bục chính (luôn an toàn) -----
        // Bước 3: chọn x của bục chính lệch ngẫu nhiên so với bục trước (kẹp trong giới hạn), rồi chọn loại bục theo trọng số
        float mainPlatformX = Mathf.Clamp(lastX + RandUtil.Range(randomGenerator, -3.2f, 3.2f), -horizontalLimit, horizontalLimit);
        int pickedIndex = RandUtil.Pick(randomGenerator, 1f, difficulty.wSpring, difficulty.wMoving, difficulty.wIce);
        // Đổi chỉ số trọng số pickedIndex thành loại bục (toán tử ba ngôi lồng nhau); pickedIndex = 0 là bục cỏ thường
        PlatformKind mainKind = pickedIndex == 1 ? PlatformKind.Spring : pickedIndex == 2 ? PlatformKind.Moving
                              : pickedIndex == 3 ? PlatformKind.Ice : PlatformKind.Grass;
        SpawnPlatform(mainKind, mainPlatformX, lastY, 1);
        lastX = mainPlatformX;

        // ----- Bục phụ (có thể là bục gỗ) -----
        Platform extraPlatform = null;
        // Bước 4: ngoài khoảng an toàn đầu game, có xác suất sinh bục phụ cách xa bục chính
        if (heightMeters >= SafeStartMeters && RandUtil.Chance(randomGenerator, difficulty.enemyChance))
        {
            float extraPlatformX;
            if (TryPickFarX(mainPlatformX, 2.0f, horizontalLimit, out extraPlatformX))
            {
                // Loại bục phụ: gỗ theo xác suất woodChance, hoặc di chuyển (40%) nếu độ khó cho phép, còn lại là cỏ
                PlatformKind extraPlatformKind = RandUtil.Chance(randomGenerator, difficulty.woodChance) ? PlatformKind.Wood
                                : (difficulty.wMoving > 0f && RandUtil.Chance(randomGenerator, 0.4f)) ? PlatformKind.Moving
                                : PlatformKind.Grass;
                extraPlatform = SpawnPlatform(extraPlatformKind, extraPlatformX, lastY + RandUtil.Range(randomGenerator, -0.5f, 0.5f), 1);
            }
        }

        // ----- Kẻ thù -----
        // Bước 5: có xác suất sinh kẻ thù, loại kẻ thù được chọn theo trọng số
        if (RandUtil.Chance(randomGenerator, difficulty.enemyChance))
        {
            int enemyTypeIndex = RandUtil.Pick(randomGenerator, difficulty.wBird, difficulty.wSpike, difficulty.wRobot, difficulty.wGhost, difficulty.wStorm);
            SpawnEnemyRow(enemyTypeIndex, mainPlatformX, previousY, lastY, middleY, horizontalLimit, extraPlatform);
        }

        // ----- Vật phẩm -----
        // Bước 6: mỗi loại vật phẩm sinh ra theo xác suất riêng của độ khó hiện tại
        if (RandUtil.Chance(randomGenerator, difficulty.coinChance)) SpawnCoins(mainPlatformX, lastY);
        if (RandUtil.Chance(randomGenerator, difficulty.starChance)) SpawnItemMid(ItemKind.Star, middleY, horizontalLimit);
        if (RandUtil.Chance(randomGenerator, difficulty.heartChance)) SpawnItemMid(ItemKind.Heart, middleY, horizontalLimit);
        if (RandUtil.Chance(randomGenerator, difficulty.diamondChance)) SpawnItemMid(ItemKind.Diamond, middleY, horizontalLimit);
        if (RandUtil.Chance(randomGenerator, difficulty.magnetChance)) SpawnItemMid(ItemKind.Magnet, middleY, horizontalLimit);
        if (RandUtil.Chance(randomGenerator, difficulty.potionChance)) SpawnItemMid(ItemKind.Potion, middleY, horizontalLimit);
    }

    // Sinh kẻ thù (và bục phụ nếu cần) cho một hàng, tránh chặn đường bục chính.
    private void SpawnEnemyRow(int enemyTypeIndex, float mainPlatformX, float previousY, float rowY, float middleY, float horizontalLimit, Platform extraPlatform)
    {
        // Mỗi loại kẻ thù (enemyTypeIndex) có cách sinh riêng; return nghĩa là bỏ qua nếu không tìm được chỗ hợp lệ
        switch (enemyTypeIndex)
        {
            case 0: // Chim: bay ngang giữa 2 hàng
                {
                    // Đặt chim ở x ngẫu nhiên, độ cao giữa hai hàng
                    float birdX = RandUtil.Range(randomGenerator, -horizontalLimit, horizontalLimit);
                    SpawnEnemy(EnemyKind.Bird, new Vector2(birdX, middleY));
                    break;
                }
            case 1: // Quái gai: đứng trên bục phụ (không bao giờ nằm trên bục chính)
                {
                    // Ưu tiên dùng bục phụ bằng cỏ làm nơi đứng; toán tử ?: trả về null nếu không phù hợp
                    Platform hostPlatform = (extraPlatform != null && extraPlatform.Kind == PlatformKind.Grass) ? extraPlatform : null;
                    // Không có bục phụ phù hợp thì tạo một bục cỏ mới xa bục chính
                    if (hostPlatform == null)
                    {
                        float hostPlatformX;
                        if (!TryPickFarX(mainPlatformX, 2.0f, horizontalLimit, out hostPlatformX)) return;
                        hostPlatform = SpawnPlatform(PlatformKind.Grass, hostPlatformX, rowY, 1);
                        if (hostPlatform == null) return;
                    }
                    // Lấy sprite quái gai để biết chiều cao, nếu thiếu thì bỏ qua
                    var enemySprite = sprites.EnemySprite(EnemyKind.Spike);
                    if (enemySprite == null) return;
                    // Đặt quái gai gần giữa bục (lệch nhẹ), y = mặt bục + nửa chiều cao sprite để chân chạm bục
                    float spawnX = hostPlatform.transform.position.x + RandUtil.Range(randomGenerator, -0.15f, 0.15f);
                    float spawnY = hostPlatform.SurfaceY + enemySprite.bounds.extents.y * 0.9f;
                    SpawnEnemy(EnemyKind.Spike, new Vector2(spawnX, spawnY));
                    break;
                }
            case 2: // Robot: tuần tra trên bục rộng
                {
                    // Robot cần bục rộng (2 đoạn) cách xa bục chính ít nhất 2.6 đơn vị
                    float hostPlatformX;
                    if (!TryPickFarX(mainPlatformX, 2.6f, horizontalLimit - 0.4f, out hostPlatformX)) return;
                    var hostPlatform = SpawnPlatform(PlatformKind.Grass, hostPlatformX, rowY, 2);
                    var enemySprite = sprites.EnemySprite(EnemyKind.Robot);
                    if (hostPlatform == null || enemySprite == null) return;
                    // Phạm vi tuần tra = nửa chiều rộng bục trừ phần thân robot, tối thiểu 0.1
                    float patrolHalfRange = Mathf.Max(0.1f, hostPlatform.HalfWidth - enemySprite.bounds.extents.x * 0.7f);
                    float spawnY = hostPlatform.SurfaceY + enemySprite.bounds.extents.y * 0.9f;
                    // Truyền khoảng tuần tra từ hostPlatformX - patrolHalfRange đến hostPlatformX + patrolHalfRange cho robot
                    SpawnEnemy(EnemyKind.Robot, new Vector2(hostPlatformX, spawnY), hostPlatformX - patrolHalfRange, hostPlatformX + patrolHalfRange);
                    break;
                }
            case 3: // Quái bóng: lơ lửng
                SpawnEnemy(EnemyKind.Ghost, new Vector2(RandUtil.Range(randomGenerator, -horizontalLimit + 1f, horizontalLimit - 1f), middleY));
                break;
            default: // Mây sấm
                SpawnEnemy(EnemyKind.StormCloud, new Vector2(RandUtil.Range(randomGenerator, -horizontalLimit + 0.5f, horizontalLimit - 0.5f), middleY + 0.8f));
                break;
        }
    }

    // ====================== Tạo đối tượng ======================
    // Tạo một bục tại (x, y), thêm vào danh sách Platforms và trả về bục đó.
    private Platform SpawnPlatform(PlatformKind kind, float x, float y, int segments)
    {
        // Bục rộng (từ 2 đoạn) dùng sprite cỏ rộng, bục thường dùng sprite theo loại; thiếu sprite thì không tạo
        Sprite platformSprite = segments >= 2 ? sprites.WideGrassSprite(randomGenerator) : sprites.PlatformSprite(kind, randomGenerator);
        if (platformSprite == null) return null;
        var platform = Platform.Create(transform, kind, platformSprite, segments, new Vector2(x, y), halfScreenWidth, randomGenerator);
        Platforms.Add(platform);
        return platform;
    }

    // Tạo một kẻ thù tại vị trí spawnPosition (minX/maxX là phạm vi di chuyển) và thêm vào danh sách Enemies.
    private void SpawnEnemy(EnemyKind kind, Vector2 spawnPosition, float minX = 0f, float maxX = 0f)
    {
        // Lấy sprite kẻ thù; thiếu thì bỏ qua
        var enemySprite = sprites.EnemySprite(kind);
        if (enemySprite == null) return;
        Enemies.Add(Enemy.Create(transform, kind, enemySprite, spawnPosition, halfScreenWidth, randomGenerator, minX, maxX));
    }

    // Tạo một vật phẩm tại vị trí spawnPosition, thêm vào danh sách Items.
    private void SpawnItem(ItemKind kind, Vector2 spawnPosition)
    {
        // Lấy sprite vật phẩm; thiếu thì bỏ qua
        var itemSprite = sprites.ItemSprite(kind);
        if (itemSprite == null) return;
        Items.Add(Pickup.Create(transform, kind, itemSprite, spawnPosition));
        // Đếm xu nằm dưới vạch đích để tính số sao cuối màn
        if (kind == ItemKind.Coin && spawnPosition.y <= FinishY) CoinsToFinish++;
    }

    // Sinh vật phẩm ở độ cao giữa hai hàng, tại vị trí x ngẫu nhiên trong giới hạn màn hình.
    private void SpawnItemMid(ItemKind kind, float middleY, float horizontalLimit)
    {
        SpawnItem(kind, new Vector2(RandUtil.Range(randomGenerator, -horizontalLimit, horizontalLimit), middleY));
    }

    /// <summary>3 kiểu xếp xu: cột dọc / vòng cung / hàng ngang.</summary>
    private void SpawnCoins(float centerX, float rowY)
    {
        // Chọn ngẫu nhiên 1 trong 3 kiểu (0, 1, 2); baseY là độ cao xu thấp nhất, horizontalLimit là giới hạn x
        int pattern = randomGenerator.Next(3);
        float baseY = rowY + 0.95f;
        float horizontalLimit = halfScreenWidth - 0.4f;

        if (pattern == 0)                        // cột dọc
        {
            // Cột dọc: 3 hoặc 4 xu xếp chồng lên nhau, cách nhau 0.55
            int coinCount = 3 + randomGenerator.Next(2);
            for (int i = 0; i < coinCount; i++) SpawnItem(ItemKind.Coin, new Vector2(centerX, baseY + i * 0.55f));
        }
        else if (pattern == 1)                   // vòng cung
        {
            // Vòng cung: 5 xu, normalizedOffset chạy từ -1 đến 1
            for (int i = 0; i < 5; i++)
            {
                // normalizedOffset là vị trí tương đối quanh tâm (-1..1); độ cao theo parabol (1 - normalizedOffset²) nên ở giữa cao nhất
                float normalizedOffset = (i - 2) / 2f;
                SpawnItem(ItemKind.Coin, new Vector2(Mathf.Clamp(centerX + normalizedOffset * 1.2f, -horizontalLimit, horizontalLimit),
                                                     baseY + 0.4f + (1f - normalizedOffset * normalizedOffset) * 0.7f));
            }
        }
        else                                     // hàng ngang
        {
            // Hàng ngang: 4 xu cách nhau 0.6, căn giữa quanh centerX và kẹp trong giới hạn màn hình
            for (int i = 0; i < 4; i++)
                SpawnItem(ItemKind.Coin, new Vector2(Mathf.Clamp(centerX + (i - 1.5f) * 0.6f, -horizontalLimit, horizontalLimit), baseY + 0.6f));
        }
    }

    // Thử chọn một tọa độ x cách avoidX ít nhất minDistance; trả về true và gán result nếu tìm được.
    private bool TryPickFarX(float avoidX, float minDistance, float horizontalLimit, out float result)
    {
        // Thử tối đa 8 lần để tìm x đủ xa avoidX
        for (int i = 0; i < 8; i++)
        {
            float candidateX = RandUtil.Range(randomGenerator, -horizontalLimit, horizontalLimit);
            // Đủ xa thì trả kết quả qua tham số out và báo thành công
            if (Mathf.Abs(candidateX - avoidX) >= minDistance) { result = candidateX; return true; }
        }
        // Thử 8 lần không được: gán giá trị mặc định (out bắt buộc phải gán) và báo thất bại
        result = 0f;
        return false;
    }
}
