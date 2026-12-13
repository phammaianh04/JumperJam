using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Bảng "Chọn chế độ": Vô cực, Qua màn, và nút Lịch sử.
/// [Observer] Phát sự kiện ModeChosen / HistoryChosen, MainMenuController sẽ lắng nghe và xử lý.
/// </summary>
public class ModeSelectPanel : UIPanel
{
    public event Action<GameMode> ModeChosen;
    public event Action HistoryChosen;

    private Text endlessStat, levelStat;

    // Tiêu đề hiển thị của bảng.
    protected override string Title => "CHỌN CHẾ ĐỘ";
    // Góc dưới-trái của bảng (tỉ lệ theo màn hình).
    protected override Vector2 AnchorMin => new Vector2(0.05f, 0.2f);
    // Góc trên-phải của bảng (tỉ lệ theo màn hình).
    protected override Vector2 AnchorMax => new Vector2(0.95f, 0.8f);

    // Dựng nội dung bên trong bảng: các thẻ chế độ và nút Lịch sử.
    protected override void BuildBody(RectTransform body)
    {
        // Xếp các thẻ theo chiều dọc, chiều rộng giãn đều, chiều cao theo nội dung.
        var v = body.gameObject.AddComponent<VerticalLayoutGroup>();
        v.spacing = 24;
        v.childControlWidth = true;
        v.childControlHeight = true;
        v.childForceExpandWidth = true;
        v.childForceExpandHeight = false;

        // Tạo thẻ Vô cực; hàm trả về Text thống kê để cập nhật mỗi lần mở bảng.
        endlessStat = BuildCard(body, "VÔ CỰC",
            "Nhảy mãi không ngừng, càng cao càng nhiều điểm. Chơi đến khi thua!",
            UIFactory.Orange, GameMode.Endless);

        // Tạo thẻ Qua màn tương tự.
        levelStat = BuildCard(body, "QUA MÀN",
            "30 màn chơi. Qua màn để mở khóa màn tiếp theo và nhận tối đa 3 sao.",
            UIFactory.Green, GameMode.Level);

        // Tạo nút Lịch sử: bấm thì phát sự kiện HistoryChosen (kiểm tra khác null trước khi gọi).
        var hist = UIFactory.MakeButton(body, "HistoryButton", "LỊCH SỬ CHƠI",
            new Color32(80, 150, 220, 255), font, 42, () => { if (HistoryChosen != null) HistoryChosen(); });
        // Đặt chiều cao cố định cho nút Lịch sử.
        var le = hist.gameObject.AddComponent<LayoutElement>();
        le.preferredHeight = 130;
        le.flexibleHeight = 0;
    }

    // Được gọi mỗi khi bảng sắp mở: cập nhật lại thông số thống kê hiển thị.
    protected override void OnOpening()
    {
        // Lấy dữ liệu đã lưu rồi ghi thống kê lên từng thẻ.
        var d = SaveManager.Instance.Data;
        // Chuỗi $"..." cho phép chèn giá trị trong {} trực tiếp vào chữ.
        endlessStat.text = $"Kỷ lục: {d.bestEndlessScore} điểm   |   Cao nhất: {d.bestEndlessHeight} m";
        // Sao đã đạt / tổng sao tối đa (mỗi màn 3 sao), và số màn đã mở.
        levelStat.text = $"Sao: {SaveManager.Instance.TotalStars()}/{GameSession.TotalLevels * 3}   |   " +
                         $"Đã mở: {SaveManager.Instance.UnlockedCount()}/{GameSession.TotalLevels} màn";
    }

    // Tạo một thẻ chế độ chơi (tiêu đề, mô tả, màu); bấm vào sẽ phát sự kiện chọn chế độ. Trả về Text thống kê của thẻ.
    private Text BuildCard(RectTransform parent, string title, string desc, Color color, GameMode mode)
    {
        // Tạo nền thẻ có màu rồi biến thành nút bấm.
        var card = UIFactory.NewRT("Card_" + mode, parent);
        var img = UIFactory.AddImage(card, color);
        var btn = card.gameObject.AddComponent<Button>();
        btn.targetGraphic = img;
        // Khi bấm: phát âm thanh, rồi báo chế độ đã chọn (?. chỉ gọi nếu có nơi đăng ký lắng nghe).
        btn.onClick.AddListener(() =>
        {
            UIFactory.Sfx("click");
            ModeChosen?.Invoke(mode);
        });

        // Thẻ cao tối thiểu 230 và co giãn theo chỗ trống.
        var le = card.gameObject.AddComponent<LayoutElement>();
        le.minHeight = 230;
        le.flexibleHeight = 1;

        // Xếp chữ bên trong thẻ theo chiều dọc, căn lề trái.
        var v = card.gameObject.AddComponent<VerticalLayoutGroup>();
        v.padding = new RectOffset(28, 28, 20, 20);
        v.spacing = 8;
        v.childAlignment = TextAnchor.MiddleLeft;
        v.childControlWidth = true;
        v.childControlHeight = true;
        v.childForceExpandWidth = true;
        v.childForceExpandHeight = false;

        // Thêm chữ tiêu đề, mô tả và dòng thống kê (để trống, được điền khi mở bảng).
        UIFactory.AddText(card, title, 46, FontStyle.Bold, Color.white, font, TextAnchor.UpperLeft);
        UIFactory.AddText(card, desc, 30, FontStyle.Normal, Color.white, font, TextAnchor.UpperLeft);
        return UIFactory.AddText(card, "", 32, FontStyle.Bold, new Color32(255, 250, 200, 255), font, TextAnchor.UpperLeft);
    }
}
