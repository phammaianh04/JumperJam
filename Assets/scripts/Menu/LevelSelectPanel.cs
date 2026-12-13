using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Bảng chọn màn: lưới 30 ô (khóa / mở / màn hiện tại, kèm 0-3 sao).
/// [Observer] Phát sự kiện LevelChosen(level).
/// </summary>
public class LevelSelectPanel : UIPanel
{
    public event Action<int> LevelChosen;

    private Text infoText;
    private RectTransform content;
    private ScrollRect scroll;

    // Tiêu đề hiển thị của bảng.
    protected override string Title => "CHỌN MÀN";
    // Góc dưới-trái của bảng (tỉ lệ theo màn hình).
    protected override Vector2 AnchorMin => new Vector2(0.04f, 0.1f);
    // Góc trên-phải của bảng (tỉ lệ theo màn hình).
    protected override Vector2 AnchorMax => new Vector2(0.96f, 0.9f);

    // Dựng nội dung bên trong bảng: lưới các ô chọn màn.
    protected override void BuildBody(RectTransform body)
    {
        // Dòng thông tin tổng sao
        var info = UIFactory.NewRT("Info", body);
        info.anchorMin = new Vector2(0, 1);
        info.anchorMax = new Vector2(1, 1);
        info.pivot = new Vector2(0.5f, 1);
        info.sizeDelta = new Vector2(0, 60);
        info.anchoredPosition = Vector2.zero;
        infoText = UIFactory.AddText(info, "", 36, FontStyle.Bold, UIFactory.Body, font);

        // Vùng cuộn
        var page = UIFactory.NewRT("Scroll", body);
        UIFactory.Stretch(page, Vector2.zero, new Vector2(0, -70));
        scroll = page.gameObject.AddComponent<ScrollRect>();

        // Viewport trong suốt, dùng RectMask2D để cắt phần nội dung tràn ra ngoài.
        var viewport = UIFactory.NewRT("Viewport", page);
        UIFactory.Stretch(viewport, Vector2.zero, Vector2.zero);
        var vImg = viewport.gameObject.AddComponent<Image>();
        vImg.color = new Color(0, 0, 0, 0);
        viewport.gameObject.AddComponent<RectMask2D>();

        // Content: vùng chứa các ô, neo ở cạnh trên và cao theo nội dung.
        content = UIFactory.NewRT("Content", viewport);
        content.anchorMin = new Vector2(0, 1);
        content.anchorMax = new Vector2(1, 1);
        content.pivot = new Vector2(0.5f, 1);
        content.sizeDelta = Vector2.zero;
        content.anchoredPosition = Vector2.zero;

        // Xếp các ô thành lưới cố định 5 cột.
        var grid = content.gameObject.AddComponent<GridLayoutGroup>();
        grid.padding = new RectOffset(10, 10, 10, 20);
        grid.cellSize = new Vector2(160, 180);
        grid.spacing = new Vector2(14, 16);
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = 5;
        grid.childAlignment = TextAnchor.UpperCenter;

        // Tự co chiều cao Content theo số ô để có thể cuộn.
        var fitter = content.gameObject.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;

        // Nối ScrollRect với viewport và content; chỉ cuộn dọc, kiểu đàn hồi.
        scroll.viewport = viewport;
        scroll.content = content;
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Elastic;
        scroll.scrollSensitivity = 40f;
    }

    // Được gọi mỗi khi bảng sắp mở: làm mới lại trạng thái các ô màn.
    protected override void OnOpening()
    {
        Refresh();
    }

    // Xóa và vẽ lại các ô chọn màn theo dữ liệu lưu hiện tại.
    private void Refresh()
    {
        var sm = SaveManager.Instance;
        infoText.text = $"Tổng sao: {sm.TotalStars()}/{GameSession.TotalLevels * 3}";

        // Xóa các ô cũ (duyệt ngược từ cuối để xóa an toàn).
        for (int i = content.childCount - 1; i >= 0; i--)
            Destroy(content.GetChild(i).gameObject);

        // Tạo lại một ô cho mỗi màn từ 1 đến tổng số màn.
        for (int level = 1; level <= GameSession.TotalLevels; level++)
            BuildCell(level, sm);

        // Cập nhật layout ngay rồi cuộn về đầu danh sách (1 = trên cùng).
        Canvas.ForceUpdateCanvases();
        scroll.verticalNormalizedPosition = 1f;
    }

    // Tạo một ô cho một màn (số màn, khóa/mở, sao...) dựa trên dữ liệu đã lưu.
    private void BuildCell(int level, SaveManager sm)
    {
        // Lấy trạng thái màn: đã mở chưa, số sao, và có phải màn hiện tại không.
        bool unlocked = sm.IsLevelUnlocked(level);
        int stars = sm.GetStars(level);
        // Màn hiện tại = đã mở, chưa có sao và đúng là màn kế tiếp cần chơi.
        bool current = unlocked && stars == 0 && level == sm.NextLevel();

        var cell = UIFactory.NewRT("Level_" + level, content);
        // Màu nền: xám nếu khóa, xanh lá nếu là màn hiện tại, cam nếu đã mở.
        Color bg = !unlocked ? UIFactory.Locked : (current ? UIFactory.Green : UIFactory.Orange);
        var img = UIFactory.AddImage(cell, bg);

        // Biến ô thành nút; màn khóa thì không bấm được và không đổi hiệu ứng.
        var btn = cell.gameObject.AddComponent<Button>();
        btn.targetGraphic = img;
        btn.interactable = unlocked;
        if (!unlocked) btn.transition = Selectable.Transition.None;
        // Lưu level vào biến riêng để lambda bên dưới dùng đúng giá trị của ô này.
        int captured = level;
        btn.onClick.AddListener(() =>
        {
            UIFactory.Sfx("click");
            LevelChosen?.Invoke(captured);
        });

        // Số màn
        var numRT = UIFactory.NewRT("Number", cell);
        numRT.anchorMin = new Vector2(0, 0.35f);
        numRT.anchorMax = new Vector2(1, 1f);
        numRT.offsetMin = Vector2.zero;
        numRT.offsetMax = Vector2.zero;
        // Màn khóa thì chữ mờ hơn (alpha 0.7).
        var numColor = unlocked ? Color.white : new Color(1, 1, 1, 0.7f);
        UIFactory.AddText(numRT, level.ToString(), 62, FontStyle.Bold, numColor, font);

        // Hàng sao / chữ "Khóa"
        var starRow = UIFactory.NewRT("Stars", cell);
        starRow.anchorMin = new Vector2(0.08f, 0.06f);
        starRow.anchorMax = new Vector2(0.92f, 0.34f);
        starRow.offsetMin = Vector2.zero;
        starRow.offsetMax = Vector2.zero;

        // Màn khóa chỉ hiện chữ "Khóa" rồi thoát, không vẽ sao.
        if (!unlocked)
        {
            UIFactory.AddText(starRow, "Khóa", 28, FontStyle.Bold, Color.white, font);
            return;
        }

        // Xếp 3 ngôi sao theo hàng ngang.
        var h = starRow.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.spacing = 4;
        h.childControlWidth = true;
        h.childControlHeight = true;
        h.childForceExpandWidth = true;
        h.childForceExpandHeight = true;

        // Vẽ 3 sao: sao thứ s sáng vàng nếu s <= số sao đạt được, ngược lại màu tắt.
        for (int s = 1; s <= 3; s++)
        {
            var sRT = UIFactory.NewRT("Star" + s, starRow);
            var sImg = sRT.gameObject.AddComponent<Image>();
            sImg.sprite = UIFactory.Star;
            sImg.preserveAspect = true;
            sImg.raycastTarget = false;
            sImg.color = s <= stars ? UIFactory.Gold : UIFactory.StarOff;
        }
    }
}
