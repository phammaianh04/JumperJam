using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Dữ liệu hiển thị ở bảng kết quả (GameManager điền).</summary>
public class ResultData
{
    public GameMode mode;
    public int level;
    public bool win;
    public int score, coins, height, stars;
    public float duration;
    public bool newBest;          // Vô cực: phá kỷ lục
    public int bestScore;         // Vô cực: kỷ lục hiện tại
    public bool unlockedNext;     // Qua màn: vừa mở khóa màn sau
    public bool hasNext;          // Qua màn: còn màn sau để chơi tiếp
}

/// <summary>Bảng kết quả cuối ván. Đóng bảng (X, Esc, bấm ra ngoài) = về menu.</summary>
public class ResultPanel : UIPanel
{
    public event Action Retry, Next, History, Menu;

    private ResultData data;
    private bool actionTaken;
    private Text headline, stats, notice;
    private Image[] starImgs;
    private GameObject starRow, nextButton;

    // Tiêu đề của bảng.
    protected override string Title => "KẾT QUẢ";
    // Góc dưới-trái của bảng (tỉ lệ theo màn hình).
    protected override Vector2 AnchorMin => new Vector2(0.06f, 0.15f);
    // Góc trên-phải của bảng (tỉ lệ theo màn hình).
    protected override Vector2 AnchorMax => new Vector2(0.94f, 0.85f);

    // Lưu dữ liệu kết quả ván chơi rồi mở bảng.
    public void Show(ResultData d)
    {
        data = d;
        Open();
    }

    // Dựng khung phần thân bảng kết quả: tiêu đề, hàng 3 sao, thống kê, thông báo và 2 hàng nút (nội dung cụ thể điền ở OnOpening).
    protected override void BuildBody(RectTransform body)
    {
        // Xếp các phần tử theo chiều dọc; chiều cao không bị ép giãn để dùng LayoutElement
        var v = body.gameObject.AddComponent<VerticalLayoutGroup>();
        v.spacing = 14;
        v.childControlWidth = true;
        v.childControlHeight = true;
        v.childForceExpandWidth = true;
        v.childForceExpandHeight = false;

        // Tiêu đề lớn (THẮNG / THUA...)
        var hRT = UIFactory.NewRT("Headline", body);
        // LayoutElement đặt chiều cao ưu tiên 100 cho tiêu đề
        hRT.gameObject.AddComponent<LayoutElement>().preferredHeight = 100;
        // Chữ ban đầu rỗng, OnOpening sẽ điền nội dung và màu
        headline = UIFactory.AddText(hRT, "", 64, FontStyle.Bold, UIFactory.Green, font);

        // 3 sao
        var sRT = UIFactory.NewRT("Stars", body);
        sRT.gameObject.AddComponent<LayoutElement>().preferredHeight = 120;
        // Hàng ngang chứa các sao, căn giữa, kích thước từng sao tự đặt
        var h = sRT.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.spacing = 14;
        h.childAlignment = TextAnchor.MiddleCenter;
        h.childControlWidth = false;
        h.childControlHeight = false;
        // Tạo 3 ảnh sao và lưu vào starImgs để tô màu sau
        starImgs = new Image[3];
        for (int i = 0; i < 3; i++)
        {
            var st = UIFactory.NewRT("Star" + i, sRT);
            st.sizeDelta = new Vector2(110, 110);
            var img = st.gameObject.AddComponent<Image>();
            img.sprite = UIFactory.Star;
            img.preserveAspect = true;
            img.raycastTarget = false;
            starImgs[i] = img;
        }
        // Lưu GameObject hàng sao để ẩn/hiện khi cần
        starRow = sRT.gameObject;

        // Thống kê
        var tRT = UIFactory.NewRT("Stats", body);
        var tle = tRT.gameObject.AddComponent<LayoutElement>();
        // Chiều cao ưu tiên 330 nhưng flexibleHeight = 1 để chiếm phần trống còn lại
        tle.preferredHeight = 330;
        tle.flexibleHeight = 1;
        stats = UIFactory.AddText(tRT, "", 42, FontStyle.Bold, UIFactory.Body, font);

        // Thông báo (kỷ lục mới / mở khóa màn)
        var nRT = UIFactory.NewRT("Notice", body);
        nRT.gameObject.AddComponent<LayoutElement>().preferredHeight = 70;
        notice = UIFactory.AddText(nRT, "", 40, FontStyle.Bold, UIFactory.Orange, font);

        // Hàng nút 1: Màn tiếp / Chơi lại
        var row1 = ButtonRow(body);
        // Nút Màn tiếp: lưu GameObject để ẩn/hiện; lambda () => Act(Next) chạy khi bấm
        nextButton = UIFactory.MakeButton(row1, "Next", "MÀN TIẾP", UIFactory.Green, font, 42, () => Act(Next)).gameObject;
        UIFactory.MakeButton(row1, "Retry", "CHƠI LẠI", UIFactory.Orange, font, 42, () => Act(Retry));

        // Hàng nút 2: Lịch sử / Menu
        var row2 = ButtonRow(body);
        // Nút Lịch sử không đóng bảng nên không qua Act, chỉ gọi event nếu có người đăng ký
        UIFactory.MakeButton(row2, "History", "LỊCH SỬ", new Color32(80, 150, 220, 255), font, 42, () => { if (History != null) History(); });
        UIFactory.MakeButton(row2, "Menu", "VỀ MENU", UIFactory.Red, font, 42, () => Act(Menu));
    }

    // Tạo một hàng nằm ngang chứa các nút và trả về RectTransform của hàng đó.
    private static RectTransform ButtonRow(RectTransform parent)
    {
        var rt = UIFactory.NewRT("Row", parent);
        // Hàng ngang cao 120, các nút con chia đều chỗ
        rt.gameObject.AddComponent<LayoutElement>().preferredHeight = 120;
        var h = rt.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.spacing = 20;
        h.childControlWidth = true;
        h.childControlHeight = true;
        h.childForceExpandWidth = true;
        h.childForceExpandHeight = true;
        return rt;
    }

    // Gọi khi bảng sắp mở: điền tiêu đề, sao, thống kê, thông báo theo dữ liệu kết quả và ẩn/hiện hàng sao, nút Màn tiếp (không có hiệu ứng).
    protected override void OnOpening()
    {
        // Chưa có dữ liệu thì không làm gì
        if (data == null) return;
        // level = true khi đang ở chế độ Qua màn
        bool level = data.mode == GameMode.Level;

        // Tiêu đề và màu chữ tùy theo chế độ và thắng/thua
        if (level)
        {
            headline.text = data.win ? "QUA MÀN " + data.level + "!" : "THUA RỒI - MÀN " + data.level;
            headline.color = data.win ? UIFactory.Green : UIFactory.Red;
        }
        else
        {
            headline.text = "HẾT LƯỢT!";
            headline.color = UIFactory.Orange;
        }

        // Chỉ hiện hàng sao khi Qua màn và thắng
        starRow.SetActive(level && data.win);
        for (int i = 0; i < starImgs.Length; i++)
            // Sao thứ i sáng vàng nếu i < số sao đạt được, ngược lại màu tắt
            starImgs[i].color = i < data.stars ? UIFactory.Gold : UIFactory.StarOff;

        // Làm tròn thời gian ra giây rồi đổi sang mm:ss (chia 60 lấy phút, phần dư là giây)
        int sec = Mathf.RoundToInt(data.duration);
        // Ghép các dòng thống kê, "\n" là xuống dòng
        stats.text = "Điểm: " + data.score +
                     "\nXu nhặt được: " + data.coins +
                     "\nĐộ cao: " + data.height + " m" +
                     "\nThời gian: " + (sec / 60).ToString("00") + ":" + (sec % 60).ToString("00");

        // Dòng thông báo: Vô cực hiện kỷ lục; Qua màn hiện mở khóa, động viên hoặc để trống
        if (!level)
        {
            notice.text = data.newBest ? "KỶ LỤC MỚI!" : "Kỷ lục: " + data.bestScore + " điểm";
            notice.color = data.newBest ? UIFactory.Orange : UIFactory.Body;
        }
        else if (data.win && data.unlockedNext)
        {
            notice.text = "Đã mở khóa màn " + (data.level + 1) + "!";
            notice.color = UIFactory.Green;
        }
        else if (!data.win)
        {
            notice.text = "Cố lên, thử lại nào!";
            notice.color = UIFactory.Body;
        }
        else notice.text = "";

        // Chỉ hiện nút Màn tiếp khi thắng Qua màn và còn màn sau
        nextButton.SetActive(level && data.win && data.hasNext);
    }

    // Đánh dấu đã chọn hành động, đóng bảng rồi gọi hành động đó.
    private void Act(Action a)
    {
        // Đặt cờ để OnClosed không coi là đóng bảng thông thường
        actionTaken = true;
        // Đóng bảng (sẽ kích hoạt OnClosed)
        Close();
        // Gọi hành động nếu có người đăng ký (kiểm tra null)
        if (a != null) a();
    }

    // Khi bảng đóng: nếu không chọn hành động nào (đóng bằng X/Esc/bấm ra ngoài) thì gọi Menu; đặt lại cờ actionTaken.
    protected override void OnClosed()
    {
        // Không chọn hành động nào (đóng bằng X/Esc/bấm ra ngoài) và có người đăng ký thì báo Menu
        if (!actionTaken && Menu != null) Menu();
        // Đặt lại cờ cho lần mở sau
        actionTaken = false;
    }
}
