using System;
using System.Collections.Generic;

/// <summary>2 chế độ chơi của Jumper Jam.</summary>
public enum GameMode
{
    Endless = 0,   // Vô cực: nhảy đến khi thua
    Level = 1      // Qua màn: 30 màn
}

/// <summary>Một dòng trong lịch sử chơi (dùng cho scene Lịch sử / Kết quả).</summary>
[Serializable]
public class GameRecord
{
    public int mode;            // (int)GameMode
    public int level;           // 0 nếu là Vô cực, 1..30 nếu là Qua màn
    public bool win;            // Qua màn: thắng/thua. Vô cực: luôn false (chỉ có điểm)
    public int score;
    public int coins;
    public int height;          // độ cao đạt được (m)
    public int stars;           // 0..3 (chỉ Qua màn)
    public float durationSec;   // thời gian chơi
    public string dateTime;     // "dd/MM/yyyy HH:mm"

    // Property chỉ đọc: đổi số nguyên `mode` đã lưu thành enum GameMode.
    public GameMode Mode => (GameMode)mode;

    // Tạo 1 bản ghi ván chơi mới từ kết quả, tự gán thời gian hiện tại làm dateTime.
    public static GameRecord Create(GameMode mode, int level, bool win, int score, int coins, int height, int stars, float durationSec)
    {
        // Dùng object initializer { } để gán các trường ngay khi tạo bản ghi.
        return new GameRecord
        {
            // Enum được ép kiểu sang int để lưu vào JSON.
            mode = (int)mode,
            level = level,
            win = win,
            score = score,
            coins = coins,
            height = height,
            stars = stars,
            durationSec = durationSec,
            // Lấy giờ máy hiện tại, định dạng ngày/tháng/năm giờ:phút.
            dateTime = DateTime.Now.ToString("dd/MM/yyyy HH:mm")
        };
    }
}

/// <summary>Toàn bộ dữ liệu lưu xuống file JSON.</summary>
[Serializable]
public class SaveData
{
    public int version = 1;
    public int lastMode = (int)GameMode.Endless;

    // Qua màn: levelStars[i] = số sao của màn (i+1). 0 = chưa qua.
    public int[] levelStars = new int[GameSession.TotalLevels];

    // Vô cực
    public int bestEndlessScore;
    public int bestEndlessHeight;

    public int totalCoins;

    // Cài đặt
    public float musicVolume = 1f;
    public float sfxVolume = 1f;
    public bool tiltEnabled = true;

    // Lịch sử (mới nhất ở đầu danh sách)
    public List<GameRecord> history = new List<GameRecord>();
}
