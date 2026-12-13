using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Bảng lịch sử chơi (tối đa 100 ván gần nhất, mới nhất ở trên). Có thống kê tổng và lọc Tất cả / Vô cực / Qua màn.
/// Dùng được ở cả StartScene lẫn GameScene.
/// </summary>
public class HistoryPanel : UIPanel
{
    private enum Filter { All, Endless, Level }

    private Filter filter = Filter.All;
    private Text summary;
    private RectTransform content;
    private ScrollRect scroll;
    private readonly List<Image> tabImgs = new List<Image>();

    // Tiêu đề của bảng.
    protected override string Title => "LỊCH SỬ CHƠI";
    // Góc dưới-trái của bảng (tỉ lệ theo màn hình).
    protected override Vector2 AnchorMin => new Vector2(0.04f, 0.07f);
    // Góc trên-phải của bảng (tỉ lệ theo màn hình).
    protected override Vector2 AnchorMax => new Vector2(0.96f, 0.93f);

    // Dựng phần thân bảng lịch sử: thống kê tổng, thanh tab lọc và vùng danh sách cuộn.
    protected override void BuildBody(RectTransform body)
    {
        // Thống kê tổng
        var sRT = UIFactory.NewRT("Summary", body);
        // Neo ngang hết chiều rộng, bám mép trên, cao 120
        sRT.anchorMin = new Vector2(0, 1); sRT.anchorMax = new Vector2(1, 1);
        sRT.pivot = new Vector2(0.5f, 1);
        sRT.sizeDelta = new Vector2(0, 120);
        sRT.anchoredPosition = Vector2.zero;
        summary = UIFactory.AddText(sRT, "", 32, FontStyle.Bold, UIFactory.Body, font);

        // Thanh lọc
        var tabs = UIFactory.NewRT("Tabs", body);
        // Thanh tab đặt ngay dưới phần thống kê (lệch xuống 126 px), cao 84, xếp ngang đều nhau
        tabs.anchorMin = new Vector2(0, 1); tabs.anchorMax = new Vector2(1, 1);
        tabs.pivot = new Vector2(0.5f, 1);
        tabs.sizeDelta = new Vector2(0, 84);
        tabs.anchoredPosition = new Vector2(0, -126);
        var h = tabs.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.spacing = 12;
        h.childControlWidth = true; h.childControlHeight = true;
        h.childForceExpandWidth = true; h.childForceExpandHeight = true;

        // Thêm 3 tab lọc
        AddTab(tabs, "TẤT CẢ", Filter.All);
        AddTab(tabs, "VÔ CỰC", Filter.Endless);
        AddTab(tabs, "QUA MÀN", Filter.Level);

        // Vùng cuộn
        var page = UIFactory.NewRT("Scroll", body);
        // Vùng cuộn phủ phần còn lại, chừa 226 px phía trên cho thống kê và tab
        UIFactory.Stretch(page, Vector2.zero, new Vector2(0, -226));
        scroll = page.gameObject.AddComponent<ScrollRect>();

        var viewport = UIFactory.NewRT("Viewport", page);
        UIFactory.Stretch(viewport, Vector2.zero, Vector2.zero);
        // Viewport cần một Image trong suốt để nhận thao tác kéo
        var vImg = viewport.gameObject.AddComponent<Image>();
        vImg.color = new Color(0, 0, 0, 0);
        // RectMask2D cắt phần nội dung tràn ra ngoài khung
        viewport.gameObject.AddComponent<RectMask2D>();

        // Content: neo mép trên, rộng hết chiều ngang, chiều cao do layout tự tính
        content = UIFactory.NewRT("Content", viewport);
        content.anchorMin = new Vector2(0, 1);
        content.anchorMax = new Vector2(1, 1);
        content.pivot = new Vector2(0.5f, 1);
        content.sizeDelta = Vector2.zero;
        content.anchoredPosition = Vector2.zero;

        // Xếp các dòng theo chiều dọc
        var v = content.gameObject.AddComponent<VerticalLayoutGroup>();
        v.padding = new RectOffset(6, 6, 6, 20);
        v.spacing = 12;
        v.childControlWidth = true;
        v.childControlHeight = true;
        v.childForceExpandWidth = true;
        v.childForceExpandHeight = false;

        // ContentSizeFitter co giãn chiều cao Content theo tổng các dòng để cuộn được
        var fitter = content.gameObject.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;

        // Nối ScrollRect với viewport/content; chỉ cuộn dọc, kiểu đàn hồi
        scroll.viewport = viewport;
        scroll.content = content;
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Elastic;
        scroll.scrollSensitivity = 40f;
    }

    // Thêm một nút tab lọc (Tất cả / Vô cực / Qua màn); bấm vào sẽ đổi bộ lọc và làm mới danh sách.
    private void AddTab(RectTransform parent, string label, Filter f)
    {
        // Lambda: khi bấm, lưu bộ lọc f (biến được lambda ghi nhớ) rồi làm mới danh sách
        var rt = UIFactory.MakeButton(parent, "Tab_" + label, label, UIFactory.Locked, font, 34, () =>
        {
            filter = f;
            Refresh();
        });
        // Lưu Image của tab để Refresh tô màu tab đang chọn
        tabImgs.Add(rt.GetComponent<Image>());
    }

    // Gọi khi bảng sắp mở: đặt lại bộ lọc về Tất cả và làm mới danh sách lịch sử.
    protected override void OnOpening()
    {
        // Mỗi lần mở đều đặt lại bộ lọc về Tất cả
        filter = Filter.All;
        Refresh();
    }

    // Xoá và dựng lại danh sách ván chơi theo bộ lọc hiện tại.
    private void Refresh()
    {
        // Lấy dữ liệu đã lưu
        var sm = SaveManager.Instance;
        var d = sm.Data;

        // Ghép dòng thống kê tổng: số ván, xu, kỷ lục, sao và số màn đã mở
        summary.text = "Ván đã chơi: " + d.history.Count + "   |   Tổng xu: " + d.totalCoins +
                       "\nKỷ lục Vô cực: " + d.bestEndlessScore + " điểm (" + d.bestEndlessHeight + " m)" +
                       "\nSao: " + sm.TotalStars() + "/" + (GameSession.TotalLevels * 3) +
                       "   |   Màn đã mở: " + sm.UnlockedCount() + "/" + GameSession.TotalLevels;
        summary.fontSize = 30;

        // Tab đang chọn tô cam, các tab khác xám (ép enum sang int = chỉ số tab)
        for (int i = 0; i < tabImgs.Count; i++)
            tabImgs[i].color = i == (int)filter ? UIFactory.Orange : UIFactory.Locked;

        // Xoá các dòng cũ; duyệt ngược để xoá an toàn
        for (int i = content.childCount - 1; i >= 0; i--)
            Destroy(content.GetChild(i).gameObject);

        // Duyệt lịch sử, bỏ qua ván không khớp bộ lọc, đếm số dòng đã hiện
        int shown = 0;
        foreach (var r in d.history)
        {
            // continue = bỏ qua ván này, sang ván kế tiếp
            if (filter == Filter.Endless && r.Mode != GameMode.Endless) continue;
            if (filter == Filter.Level && r.Mode != GameMode.Level) continue;
            BuildRow(r);
            shown++;
        }

        // Không có dòng nào thì hiện thông báo trống
        if (shown == 0)
        {
            var e = UIFactory.NewRT("Empty", content);
            e.gameObject.AddComponent<LayoutElement>().preferredHeight = 160;
            UIFactory.AddText(e, "Chưa có ván nào. Chơi thử nhé!", 38, FontStyle.Bold, UIFactory.Body, font);
        }

        // Ép Unity tính lại layout ngay để việc cuộn lên đầu chính xác
        Canvas.ForceUpdateCanvases();
        // 1 = cuộn lên đầu danh sách
        scroll.verticalNormalizedPosition = 1f;
    }

    // Dựng một dòng hiển thị thông tin của một ván chơi (điểm, xu, độ cao, thời gian, ngày giờ, sao).
    private void BuildRow(GameRecord r)
    {
        bool endless = r.Mode == GameMode.Endless;

        // Khung dòng: nền + chiều cao 150
        var row = UIFactory.NewRT("Row", content);
        UIFactory.AddImage(row, UIFactory.Row);
        row.gameObject.AddComponent<LayoutElement>().preferredHeight = 150;

        // Dải màu bên trái: cam = Vô cực, xanh = thắng, đỏ = thua
        var accent = UIFactory.NewRT("Accent", row);
        accent.anchorMin = new Vector2(0, 0); accent.anchorMax = new Vector2(0, 1);
        accent.pivot = new Vector2(0, 0.5f);
        accent.sizeDelta = new Vector2(16, -16);
        accent.anchoredPosition = new Vector2(10, 0);
        UIFactory.AddImage(accent, endless ? UIFactory.Orange : (r.win ? UIFactory.Green : UIFactory.Red));

        // Tiêu đề
        var title = UIFactory.NewRT("Title", row);
        title.anchorMin = new Vector2(0, 0.5f); title.anchorMax = new Vector2(0.62f, 1);
        title.offsetMin = new Vector2(40, 0); title.offsetMax = new Vector2(0, -8);
        string tt = endless ? "VÔ CỰC" : "MÀN " + r.level + (r.win ? " - THẮNG" : " - THUA");
        UIFactory.AddText(title, tt, 36, FontStyle.Bold, UIFactory.Title, font, TextAnchor.MiddleLeft);

        // Thống kê
        var st = UIFactory.NewRT("Stats", row);
        st.anchorMin = new Vector2(0, 0); st.anchorMax = new Vector2(1, 0.5f);
        st.offsetMin = new Vector2(40, 8); st.offsetMax = new Vector2(-170, 0);
        // Làm tròn thời gian ra giây rồi đổi sang mm:ss
        int sec = Mathf.RoundToInt(r.durationSec);
        string line = "Điểm " + r.score + "  |  Xu " + r.coins + "  |  " + r.height + " m  |  " +
                      (sec / 60).ToString("00") + ":" + (sec % 60).ToString("00");
        UIFactory.AddText(st, line, 28, FontStyle.Normal, UIFactory.Body, font, TextAnchor.MiddleLeft);

        // Ngày giờ (phải trên)
        var dt = UIFactory.NewRT("Date", row);
        dt.anchorMin = new Vector2(0.5f, 0.5f); dt.anchorMax = new Vector2(1, 1);
        dt.offsetMin = new Vector2(0, 0); dt.offsetMax = new Vector2(-16, -8);
        UIFactory.AddText(dt, r.dateTime, 24, FontStyle.Normal, UIFactory.Locked, font, TextAnchor.MiddleRight);

        // Sao (chỉ Qua màn thắng) - góc phải dưới
        if (!endless && r.win)
        {
            var sr = UIFactory.NewRT("Stars", row);
            sr.anchorMin = sr.anchorMax = new Vector2(1, 0.25f);
            sr.pivot = new Vector2(1, 0.5f);
            sr.sizeDelta = new Vector2(150, 44);
            sr.anchoredPosition = new Vector2(-16, 0);
            var h = sr.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 4;
            h.childControlWidth = true; h.childControlHeight = true;
            h.childForceExpandWidth = true; h.childForceExpandHeight = true;
            // Vẽ 3 sao; sao s sáng vàng nếu s <= số sao đạt được
            for (int s = 1; s <= 3; s++)
            {
                var o = UIFactory.NewRT("S" + s, sr);
                var img = o.gameObject.AddComponent<Image>();
                img.sprite = UIFactory.Star;
                img.preserveAspect = true;
                img.raycastTarget = false;
                img.color = s <= r.stars ? UIFactory.Gold : UIFactory.StarOff;
            }
        }
    }
}
