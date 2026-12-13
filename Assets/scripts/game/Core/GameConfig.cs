using System;
using UnityEngine;

public enum PlatformKind { Grass, Spring, Wood, Ice, Moving }
public enum EnemyKind { Bird, Spike, Ghost, Robot, StormCloud }
public enum ItemKind { Coin, Star, Heart, Diamond, Magnet, Potion }

/// <summary>
/// Toàn bộ số liệu cân bằng game nằm ở đây - muốn chỉnh độ khó/độ nảy/điểm thì sửa file này.
/// Đơn vị: world unit. Camera orthographic size = 5 -> màn hình cao 10 unit.
/// </summary>
/// 
/// Chim sẽ xuất hiện từ khoảng 20 m, quái gai từ 60 m, robot từ 120 m, quái bóng từ 200 m và mây sấm từ 300 m
public static class GameConfig
{
    // ----- Vật lý -----
    public const float Gravity = -26f;
    public const float JumpVelocity = 13.5f;      // nảy thường  -> cao ~3.5 unit
    public const float SpringVelocity = 21f;      // bục lò xo   -> cao ~8.5 unit
    public const float StompVelocity = 11f;       // nhảy lên đầu kẻ thù
    public const float MoveSpeed = 6f;            // tốc độ đi ngang tối đa
    public const float MoveAccel = 45f;
    public const float IceAccel = 5f;             // gia tốc khi đang trượt trên băng
    public const float IceSlideTime = 1.1f;

    // ----- Nhân vật -----
    public const int MaxHearts = 3;
    public const float InvulnerableTime = 1.6f;   // bất tử sau khi bị thương
    public const float MagnetDuration = 6f;
    public const float MagnetRadius = 3.4f;

    // ----- Độ cao -----
    public const float UnitsToMeters = 1f;        // 1 unit = 1 m

    // ----- Điểm -----  (điểm = độ cao(m) + điểm thưởng)
    public const int CoinScore = 10;
    public const int StarScore = 100;
    public const int DiamondScore = 250;
    public const int StompScore = 50;
    public const int FullHeartScore = 20;         // nhặt tim khi đã đầy tim

    // ----- Qua màn -----
    // 1 sao: qua màn. +1 sao nếu còn >= 2 tim lúc về đích. +1 sao nếu nhặt >= 70% xu của màn.
    public const int Star2MinHearts = 2;
    public const float Star3CoinRatio = 0.7f;

    /// <summary>Độ cao cần đạt (m) để qua màn: màn 1 = 50 m ... màn 30 = 398 m.</summary>
    // Trả về độ cao (mét) cần đạt để qua màn theo số màn: màn càng cao thì đích càng xa.
    public static int TargetHeight(int level) { return 50 + (Mathf.Max(1, level) - 1) * 12; }
}

/// <summary>Các tham số độ khó theo độ cao (Vô cực) hoặc theo số màn (Qua màn). d = 0..1.</summary>
public struct Difficulty
{
    public float d;
    public float gapMin, gapMax;                 // khoảng cách dọc giữa 2 hàng bục (tối đa < độ cao nhảy 3.5)
    public float extraChance;                    // xác suất có thêm bục phụ trong hàng
    public float woodChance;                     // xác suất bục phụ là bục gỗ
    public float wSpring, wMoving, wIce;         // trọng số loại bục chính (bục cỏ có trọng số 1)
    public float enemyChance;                    // xác suất mỗi hàng có kẻ thù
    public float wBird, wSpike, wRobot, wGhost, wStorm;   // trọng số từng loại kẻ thù (0 = chưa xuất hiện)
    public float coinChance, starChance, heartChance, diamondChance, magnetChance, potionChance;

    // Tính các thông số độ khó (khoảng cách bục, tỉ lệ kẻ thù, vật phẩm...) theo chế độ chơi, màn và độ cao hiện tại.
    public static Difficulty Get(GameMode mode, int level, float heightM)
    {
        float d;
        // Chế độ Vô cực: độ khó chỉ phụ thuộc độ cao hiện tại
        if (mode == GameMode.Endless)
            d = Mathf.Clamp01(heightM / 1000f);                       // đạt độ khó tối đa ở 1000 m
        else
            // Chế độ Qua màn: 92% độ khó tính theo số màn (1..30), 8% còn lại theo tiến độ độ cao trong màn
            d = Mathf.Clamp01((level - 1) / 29f * 0.92f +
                              0.08f * Mathf.Clamp01(heightM / GameConfig.TargetHeight(level)));

        // Tạo struct kết quả bằng object initializer, gán sẵn d
        var p = new Difficulty { d = d };
        // Lerp(a, b, d): nội suy tuyến tính - d = 0 ra a, d = 1 ra b, nên khoảng cách bục tăng dần theo độ khó
        p.gapMin = Mathf.Lerp(1.3f, 1.9f, d);
        p.gapMax = Mathf.Lerp(1.9f, 2.95f, d);
        p.extraChance = Mathf.Lerp(0.6f, 0.2f, d);

        // Toán tử ?: - nếu d chưa đủ ngưỡng thì xác suất = 0 (chưa xuất hiện bục gỗ), ngược lại nội suy theo d
        p.woodChance = d < 0.05f ? 0f : Mathf.Lerp(0.25f, 0.5f, d);
        p.wSpring = 0.07f;
        p.wMoving = d < 0.10f ? 0f : Mathf.Lerp(0.05f, 0.28f, d);
        p.wIce = d < 0.20f ? 0f : Mathf.Lerp(0.05f, 0.22f, d);

        // Chim sẽ xuất hiện từ khoảng 20 m, quái gai từ 60 m, robot từ 120 m, quái bóng từ 200 m và mây sấm từ 300 m
        // Kẻ thù chỉ có khi d >= 0.02, sau đó xác suất mỗi hàng tăng dần theo d
        p.enemyChance = d < 0.02f ? 0f : Mathf.Lerp(0.15f, 0.38f, d);
        p.wBird = d >= 0.02f ? 1f : 0f;
        p.wSpike = d >= 0.06f ? 0.8f : 0f;
        p.wRobot = d >= 0.12f ? 0.7f : 0f;
        p.wGhost = d >= 0.20f ? 0.6f : 0f;
        p.wStorm = d >= 0.30f ? 0.5f : 0f;

        // Tỉ lệ vật phẩm: hầu hết cố định, riêng kim cương tăng dần theo độ khó
        p.coinChance = 0.5f;
        p.starChance = 0.04f;
        p.heartChance = 0.035f;
        p.diamondChance = Mathf.Lerp(0.01f, 0.025f, d);
        p.magnetChance = 0.02f;
        p.potionChance = 0.015f;
        return p;
    }
}

public static class RandUtil
{
    // Trả về số thực ngẫu nhiên trong khoảng [a, b) dùng bộ random r.
    public static float Range(System.Random r, float a, float b) { return a + (float)r.NextDouble() * (b - a); }
    // Trả về true với xác suất p (0..1), ví dụ p = 0.3 nghĩa là 30% trả về true.
    public static bool Chance(System.Random r, float p) { return r.NextDouble() < p; }

    /// <summary>Chọn 1 chỉ số theo trọng số.</summary>
    public static int Pick(System.Random r, params float[] w)
    {
        // Bước 1: cộng tổng trọng số (trọng số âm được coi là 0)
        float sum = 0f;
        for (int i = 0; i < w.Length; i++) sum += Mathf.Max(0f, w[i]);
        // Tổng bằng 0 nghĩa là không có lựa chọn hợp lệ nào -> trả về chỉ số 0
        if (sum <= 0f) return 0;
        // Bước 2: bốc một điểm ngẫu nhiên t trong khoảng [0, tổng)
        float t = (float)r.NextDouble() * sum;
        // Bước 3: trừ dần trọng số; khi t <= 0 thì chọn chỉ số đó (trọng số càng lớn càng dễ trúng)
        for (int i = 0; i < w.Length; i++)
        {
            t -= Mathf.Max(0f, w[i]);
            if (t <= 0f) return i;
        }
        // Phòng khi sai số số thực làm vòng lặp không trả về: chọn phần tử cuối
        return w.Length - 1;
    }
}

/// <summary>Sprite sinh bằng code (ô trắng 1x1 unit) dùng cho tia sét, vạch đích.</summary>
public static class GameFx
{
    private static Sprite white;
    // Thuộc tính trả về sprite ô trắng 1x1 unit; tạo bằng code ở lần gọi đầu tiên rồi dùng lại (cache).
    public static Sprite White
    {
        get
        {
            // Chỉ tạo sprite ở lần gọi đầu (white còn null), các lần sau dùng lại bản đã tạo
            if (white == null)
            {
                // Tạo texture 4x4 pixel, không dùng mipmap
                var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false);
                // Point: giữ ảnh sắc nét, không làm mờ khi phóng to
                tex.filterMode = FilterMode.Point;
                // Mảng 16 pixel (4x4) rồi tô toàn bộ màu trắng đục
                var px = new Color32[16];
                for (int i = 0; i < px.Length; i++) px[i] = new Color32(255, 255, 255, 255);
                // Ghi mảng pixel vào texture
                tex.SetPixels32(px);
                // Apply: đẩy dữ liệu pixel lên GPU để có hiệu lực
                tex.Apply();
                // Tạo sprite từ texture: pivot ở giữa (0.5, 0.5), 4 pixel = 1 unit nên sprite rộng đúng 1 unit
                white = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4f);   // 4px = 1 unit
            }
            return white;
        }
    }
}
