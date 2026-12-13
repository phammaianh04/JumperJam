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
    public readonly List<Platform> Platforms = new List<Platform>();
    public readonly List<Enemy> Enemies = new List<Enemy>();
    public readonly List<Pickup> Items = new List<Pickup>();

    /// <summary>Mặt bục xuất phát: độ cao 0 m tính từ đây.</summary>
    public float OriginY { get; private set; }
    /// <summary>y của vạch đích (chỉ Qua màn, Vô cực = vô hạn).</summary>
    public float FinishY { get; private set; } = float.PositiveInfinity;
    /// <summary>Tổng số xu đã sinh ra từ đầu màn đến vạch đích (để tính sao).</summary>
    public int CoinsToFinish { get; private set; }

    private GameSprites sprites;
    private GameMode mode;
    private int level;
    private float halfW;
    private float lastY, lastX;
    private System.Random rng;

    private const float SpawnMargin = 7f;     // sinh trước phía trên camera bao nhiêu unit

    private const float SafeStartMeters = 15f;   // 15 m đầu tiên không có kẻ thù

    // Khởi tạo thế giới: lưu cấu hình, tạo bộ random, đặt bục xuất phát và (chế độ Qua màn) vạch đích.
    public void Init(GameSprites sp, GameMode m, int lvl, float startSurfaceY, float halfScreenW)
    {
        sprites = sp;
        mode = m;
        level = lvl;
        halfW = halfScreenW;

        // Qua màn: seed cố định theo số màn (cùng màn = cùng bố cục); Vô cực: seed theo thời gian nên mỗi ván khác nhau
        rng = mode == GameMode.Level ? new System.Random(level * 7919 + 13)
                                     : new System.Random(Environment.TickCount);

        // Bước 1: tạo bục xuất phát rộng (2 đoạn) ở giữa
        // Bục xuất phát: rộng, nằm giữa
        var start = Platform.Create(transform, PlatformKind.Grass, sprites.WideGrassSprite(rng), 2,
                                    new Vector2(0f, 0f), halfW, rng);
        // Bước 2: tính tâm bục sao cho mặt bục nằm đúng độ cao startSurfaceY
        float centerY = startSurfaceY - (start.SurfaceY - 0f);        // đặt sao cho mặt bục đúng startSurfaceY
        start.transform.position = new Vector3(0f, centerY, 0f);
        Platforms.Add(start);

        // Bước 3: ghi nhớ mốc độ cao gốc và vị trí bục cuối cùng để sinh các hàng tiếp theo
        OriginY = start.SurfaceY;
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
        var go = new GameObject("FinishLine");
        go.transform.SetParent(transform, false);
        go.transform.position = new Vector3(0f, FinishY, 0f);
        go.transform.localScale = new Vector3(halfW * 2f + 4f, 0.14f, 1f);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = GameFx.White;
        sr.color = new Color(1f, 0.84f, 0.25f, 0.95f);
        sr.sortingOrder = -1;
    }

    /// <summary>Gọi mỗi frame: sinh thêm phía trên, dọn đối tượng đã rơi khỏi màn hình.</summary>
    public void Tick(float camY, float camHalfH)
    {
        // Tính mép trên và mép dưới vùng nhìn thấy của camera
        float top = camY + camHalfH;
        float bottom = camY - camHalfH;

        // Còn thiếu hàng phía trên camera (cộng thêm vùng đệm) và chưa vượt quá vạch đích thì sinh tiếp một hàng
        while (lastY < top + SpawnMargin && lastY < FinishY + 4f) SpawnRow();

        // Dọn các đối tượng đã rơi xuống dưới màn hình để tiết kiệm bộ nhớ
        Cleanup(Platforms, bottom - 3f);
        Cleanup(Enemies, bottom - 3f);
        Cleanup(Items, bottom - 3f);
    }

    // Duyệt ngược danh sách, xóa phần tử đã bị hủy hoặc thấp hơn minY (rơi khỏi màn hình) và Destroy object đó.
    private static void Cleanup<T>(List<T> list, float minY) where T : Component
    {
        // Duyệt ngược để RemoveAt không làm lệch chỉ số các phần tử chưa duyệt
        for (int i = list.Count - 1; i >= 0; i--)
        {
            var c = list[i];
            // Object đã bị Unity hủy (null) thì chỉ cần bỏ khỏi danh sách
            if (c == null) { list.RemoveAt(i); continue; }
            // Thấp hơn mốc minY (đã rơi khỏi màn hình) thì hủy object và bỏ khỏi danh sách
            if (c.transform.position.y < minY)
            {
                Destroy(c.gameObject);
                list.RemoveAt(i);
            }
        }
    }

    // ====================== Sinh 1 hàng ======================
    // Sinh một hàng mới phía trên: 1 bục chính an toàn, thêm bục phụ, kẻ thù và vật phẩm theo độ khó.
    private void SpawnRow()
    {
        // Bước 1: đổi độ cao hiện tại sang mét rồi lấy bộ thông số độ khó tương ứng
        float heightM = (lastY - OriginY) * GameConfig.UnitsToMeters;
        var p = Difficulty.Get(mode, level, heightM);

        // Bước 2: nhảy lên hàng mới cao hơn một khoảng ngẫu nhiên; midY là độ cao giữa hai hàng, limit là giới hạn x để bục không ra ngoài màn hình
        float prevY = lastY;
        float gap = RandUtil.Range(rng, p.gapMin, p.gapMax);
        lastY += gap;
        float midY = prevY + gap * 0.5f;
        float limit = halfW - 0.75f;

        // ----- Bục chính (luôn an toàn) -----
        // Bước 3: chọn x của bục chính lệch ngẫu nhiên so với bục trước (kẹp trong giới hạn), rồi chọn loại bục theo trọng số
        float x = Mathf.Clamp(lastX + RandUtil.Range(rng, -3.2f, 3.2f), -limit, limit);
        int k = RandUtil.Pick(rng, 1f, p.wSpring, p.wMoving, p.wIce);
        // Đổi chỉ số trọng số k thành loại bục (toán tử ba ngôi lồng nhau); k = 0 là bục cỏ thường
        PlatformKind mainKind = k == 1 ? PlatformKind.Spring : k == 2 ? PlatformKind.Moving
                              : k == 3 ? PlatformKind.Ice : PlatformKind.Grass;
        SpawnPlatform(mainKind, x, lastY, 1);
        lastX = x;

        // ----- Bục phụ (có thể là bục gỗ) -----
        Platform extra = null;
        // Bước 4: ngoài khoảng an toàn đầu game, có xác suất sinh bục phụ cách xa bục chính
        if (heightM >= SafeStartMeters && RandUtil.Chance(rng, p.enemyChance))
        {
            float ex;
            if (TryPickFarX(x, 2.0f, limit, out ex))
            {
                // Loại bục phụ: gỗ theo xác suất woodChance, hoặc di chuyển (40%) nếu độ khó cho phép, còn lại là cỏ
                PlatformKind ek = RandUtil.Chance(rng, p.woodChance) ? PlatformKind.Wood
                                : (p.wMoving > 0f && RandUtil.Chance(rng, 0.4f)) ? PlatformKind.Moving
                                : PlatformKind.Grass;
                extra = SpawnPlatform(ek, ex, lastY + RandUtil.Range(rng, -0.5f, 0.5f), 1);
            }
        }

        // ----- Kẻ thù -----
        // Bước 5: có xác suất sinh kẻ thù, loại kẻ thù được chọn theo trọng số
        if (RandUtil.Chance(rng, p.enemyChance))
        {
            int e = RandUtil.Pick(rng, p.wBird, p.wSpike, p.wRobot, p.wGhost, p.wStorm);
            SpawnEnemyRow(e, x, prevY, lastY, midY, limit, extra);
        }

        // ----- Vật phẩm -----
        // Bước 6: mỗi loại vật phẩm sinh ra theo xác suất riêng của độ khó hiện tại
        if (RandUtil.Chance(rng, p.coinChance)) SpawnCoins(x, lastY);
        if (RandUtil.Chance(rng, p.starChance)) SpawnItemMid(ItemKind.Star, midY, limit);
        if (RandUtil.Chance(rng, p.heartChance)) SpawnItemMid(ItemKind.Heart, midY, limit);
        if (RandUtil.Chance(rng, p.diamondChance)) SpawnItemMid(ItemKind.Diamond, midY, limit);
        if (RandUtil.Chance(rng, p.magnetChance)) SpawnItemMid(ItemKind.Magnet, midY, limit);
        if (RandUtil.Chance(rng, p.potionChance)) SpawnItemMid(ItemKind.Potion, midY, limit);
    }

    // Sinh kẻ thù (và bục phụ nếu cần) cho một hàng, tránh chặn đường bục chính.
    private void SpawnEnemyRow(int e, float mainX, float prevY, float rowY, float midY, float limit, Platform extra)
    {
        // Mỗi loại kẻ thù (e) có cách sinh riêng; return nghĩa là bỏ qua nếu không tìm được chỗ hợp lệ
        switch (e)
        {
            case 0: // Chim: bay ngang giữa 2 hàng
                {
                    // Đặt chim ở x ngẫu nhiên, độ cao giữa hai hàng
                    float bx = RandUtil.Range(rng, -limit, limit);
                    SpawnEnemy(EnemyKind.Bird, new Vector2(bx, midY));
                    break;
                }
            case 1: // Quái gai: đứng trên bục phụ (không bao giờ nằm trên bục chính)
                {
                    // Ưu tiên dùng bục phụ bằng cỏ làm nơi đứng; toán tử ?: trả về null nếu không phù hợp
                    Platform host = (extra != null && extra.Kind == PlatformKind.Grass) ? extra : null;
                    // Không có bục phụ phù hợp thì tạo một bục cỏ mới xa bục chính
                    if (host == null)
                    {
                        float hx;
                        if (!TryPickFarX(mainX, 2.0f, limit, out hx)) return;
                        host = SpawnPlatform(PlatformKind.Grass, hx, rowY, 1);
                        if (host == null) return;
                    }
                    // Lấy sprite quái gai để biết chiều cao, nếu thiếu thì bỏ qua
                    var sp = sprites.EnemySprite(EnemyKind.Spike);
                    if (sp == null) return;
                    // Đặt quái gai gần giữa bục (lệch nhẹ), y = mặt bục + nửa chiều cao sprite để chân chạm bục
                    float sx = host.transform.position.x + RandUtil.Range(rng, -0.15f, 0.15f);
                    float sy = host.SurfaceY + sp.bounds.extents.y * 0.9f;
                    SpawnEnemy(EnemyKind.Spike, new Vector2(sx, sy));
                    break;
                }
            case 2: // Robot: tuần tra trên bục rộng
                {
                    // Robot cần bục rộng (2 đoạn) cách xa bục chính ít nhất 2.6 đơn vị
                    float hx;
                    if (!TryPickFarX(mainX, 2.6f, limit - 0.4f, out hx)) return;
                    var host = SpawnPlatform(PlatformKind.Grass, hx, rowY, 2);
                    var sp = sprites.EnemySprite(EnemyKind.Robot);
                    if (host == null || sp == null) return;
                    // Phạm vi tuần tra = nửa chiều rộng bục trừ phần thân robot, tối thiểu 0.1
                    float half = Mathf.Max(0.1f, host.HalfWidth - sp.bounds.extents.x * 0.7f);
                    float sy = host.SurfaceY + sp.bounds.extents.y * 0.9f;
                    // Truyền khoảng tuần tra từ hx - half đến hx + half cho robot
                    SpawnEnemy(EnemyKind.Robot, new Vector2(hx, sy), hx - half, hx + half);
                    break;
                }
            case 3: // Quái bóng: lơ lửng
                SpawnEnemy(EnemyKind.Ghost, new Vector2(RandUtil.Range(rng, -limit + 1f, limit - 1f), midY));
                break;
            default: // Mây sấm
                SpawnEnemy(EnemyKind.StormCloud, new Vector2(RandUtil.Range(rng, -limit + 0.5f, limit - 0.5f), midY + 0.8f));
                break;
        }
    }

    // ====================== Tạo đối tượng ======================
    // Tạo một bục tại (x, y), thêm vào danh sách Platforms và trả về bục đó.
    private Platform SpawnPlatform(PlatformKind kind, float x, float y, int segments)
    {
        // Bục rộng (từ 2 đoạn) dùng sprite cỏ rộng, bục thường dùng sprite theo loại; thiếu sprite thì không tạo
        Sprite s = segments >= 2 ? sprites.WideGrassSprite(rng) : sprites.PlatformSprite(kind, rng);
        if (s == null) return null;
        var pl = Platform.Create(transform, kind, s, segments, new Vector2(x, y), halfW, rng);
        Platforms.Add(pl);
        return pl;
    }

    // Tạo một kẻ thù tại vị trí pos (minX/maxX là phạm vi di chuyển) và thêm vào danh sách Enemies.
    private void SpawnEnemy(EnemyKind kind, Vector2 pos, float minX = 0f, float maxX = 0f)
    {
        // Lấy sprite kẻ thù; thiếu thì bỏ qua
        var s = sprites.EnemySprite(kind);
        if (s == null) return;
        Enemies.Add(Enemy.Create(transform, kind, s, pos, halfW, rng, minX, maxX));
    }

    // Tạo một vật phẩm tại vị trí pos, thêm vào danh sách Items.
    private void SpawnItem(ItemKind kind, Vector2 pos)
    {
        // Lấy sprite vật phẩm; thiếu thì bỏ qua
        var s = sprites.ItemSprite(kind);
        if (s == null) return;
        Items.Add(Pickup.Create(transform, kind, s, pos));
        // Đếm xu nằm dưới vạch đích để tính số sao cuối màn
        if (kind == ItemKind.Coin && pos.y <= FinishY) CoinsToFinish++;
    }

    // Sinh vật phẩm ở độ cao giữa hai hàng, tại vị trí x ngẫu nhiên trong giới hạn màn hình.
    private void SpawnItemMid(ItemKind kind, float midY, float limit)
    {
        SpawnItem(kind, new Vector2(RandUtil.Range(rng, -limit, limit), midY));
    }

    /// <summary>3 kiểu xếp xu: cột dọc / vòng cung / hàng ngang.</summary>
    private void SpawnCoins(float x, float rowY)
    {
        // Chọn ngẫu nhiên 1 trong 3 kiểu (0, 1, 2); baseY là độ cao xu thấp nhất, lim là giới hạn x
        int pattern = rng.Next(3);
        float baseY = rowY + 0.95f;
        float lim = halfW - 0.4f;

        if (pattern == 0)                        // cột dọc
        {
            // Cột dọc: 3 hoặc 4 xu xếp chồng lên nhau, cách nhau 0.55
            int n = 3 + rng.Next(2);
            for (int i = 0; i < n; i++) SpawnItem(ItemKind.Coin, new Vector2(x, baseY + i * 0.55f));
        }
        else if (pattern == 1)                   // vòng cung
        {
            // Vòng cung: 5 xu, u chạy từ -1 đến 1
            for (int i = 0; i < 5; i++)
            {
                // u là vị trí tương đối quanh tâm (-1..1); độ cao theo parabol (1 - u²) nên ở giữa cao nhất
                float u = (i - 2) / 2f;
                SpawnItem(ItemKind.Coin, new Vector2(Mathf.Clamp(x + u * 1.2f, -lim, lim),
                                                     baseY + 0.4f + (1f - u * u) * 0.7f));
            }
        }
        else                                     // hàng ngang
        {
            // Hàng ngang: 4 xu cách nhau 0.6, căn giữa quanh x và kẹp trong giới hạn màn hình
            for (int i = 0; i < 4; i++)
                SpawnItem(ItemKind.Coin, new Vector2(Mathf.Clamp(x + (i - 1.5f) * 0.6f, -lim, lim), baseY + 0.6f));
        }
    }

    // Thử chọn một tọa độ x cách avoidX ít nhất minDist; trả về true và gán result nếu tìm được.
    private bool TryPickFarX(float avoidX, float minDist, float limit, out float result)
    {
        // Thử tối đa 8 lần để tìm x đủ xa avoidX
        for (int i = 0; i < 8; i++)
        {
            float cand = RandUtil.Range(rng, -limit, limit);
            // Đủ xa thì trả kết quả qua tham số out và báo thành công
            if (Mathf.Abs(cand - avoidX) >= minDist) { result = cand; return true; }
        }
        // Thử 8 lần không được: gán giá trị mặc định (out bắt buộc phải gán) và báo thất bại
        result = 0f;
        return false;
    }
}
