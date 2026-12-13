using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

/// <summary>
/// [Factory] Các hàm dựng UI bằng code dùng chung cho mọi panel (cùng phong cách với GuideModal).
/// </summary>
public static class UIFactory
{
    // ---------- Bảng màu ----------
    public static readonly Color Overlay = new Color(0f, 0f, 0f, 0.65f);
    public static readonly Color Border = new Color32(122, 76, 32, 255);
    public static readonly Color Panel = new Color32(255, 245, 218, 255);
    public static readonly Color Row = new Color32(255, 252, 240, 255);
    public static readonly Color Title = new Color32(122, 76, 32, 255);
    public static readonly Color Body = new Color32(84, 64, 44, 255);
    public static readonly Color Orange = new Color32(255, 172, 40, 255);
    public static readonly Color Green = new Color32(88, 190, 70, 255);
    public static readonly Color Red = new Color32(236, 88, 88, 255);
    public static readonly Color Locked = new Color32(170, 160, 148, 255);
    public static readonly Color Gold = new Color32(255, 214, 64, 255);
    public static readonly Color StarOff = new Color(0f, 0f, 0f, 0.25f);

    // ---------- Sprite sinh bằng code ----------
    private static Sprite round, star;

    public static Sprite Round
    {
        get { if (round == null) round = MakeRoundedSprite(64, 22); return round; }
    }

    public static Sprite Star
    {
        get { if (star == null) star = MakeStarSprite(96); return star; }
    }

    // ---------- Cơ bản ----------
    // Phát âm thanh hiệu ứng theo tên.
    public static void Sfx(string sfxName)
    {
        if (string.IsNullOrEmpty(sfxName) || AudioManager.Instance == null) return;
        AudioManager.Play(sfxName);
    }

    // Lấy font để dùng: ưu tiên font tùy chỉnh, nếu null thì dùng font mặc định.
    public static Font GetFont(Font custom)
    {
        if (custom != null) return custom;
        Font f = null;
        // Thử lấy font có sẵn của Unity; nếu lỗi thì bỏ qua và dùng phương án dự phòng bên dưới
        try { f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); } catch { }
        // Dự phòng: tạo font động từ font Arial của hệ điều hành
        if (f == null) f = Font.CreateDynamicFontFromOSFont("Arial", 16);
        return f;
    }

    // Tạo GameObject mới có RectTransform, gắn làm con của parent.
    public static RectTransform NewRT(string name, Transform parent)
    {
        // Tạo GameObject mới đã có sẵn RectTransform
        var go = new GameObject(name, typeof(RectTransform));
        var rt = go.GetComponent<RectTransform>();
        // SetParent(parent, false): giữ toạ độ local, không bị biến dạng theo parent
        rt.SetParent(parent, false);
        return rt;
    }

    // Kéo giãn RectTransform phủ kín parent với khoảng lùi offMin/offMax.
    public static void Stretch(RectTransform rt, Vector2 offMin, Vector2 offMax)
    {
        // Neo 4 góc (0,0)-(1,1) = phủ kín parent; offset là khoảng lề
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = offMin;
        rt.offsetMax = offMax;
    }

    // Kéo giãn RectTransform theo chiều ngang ở sát mép trên với chiều cao, vị trí y và lề hai bên.
    public static void TopStretch(RectTransform rt, float height, float y, float sidePad)
    {
        // Neo ngang kín parent và sát mép trên (y = 1)
        rt.anchorMin = new Vector2(0, 1);
        rt.anchorMax = new Vector2(1, 1);
        // Pivot ở giữa-trên để y tính từ mép trên
        rt.pivot = new Vector2(0.5f, 1);
        // sizeDelta.x âm = chiều rộng bằng parent trừ lề hai bên
        rt.sizeDelta = new Vector2(-2f * sidePad, height);
        rt.anchoredPosition = new Vector2(0, y);
    }

    // Thêm component Image với màu cho trước (bo góc nếu rounded = true) rồi trả về Image đó.
    public static Image AddImage(RectTransform rt, Color color, bool rounded = true)
    {
        var img = rt.gameObject.AddComponent<Image>();
        // Nếu rounded: dùng sprite bo góc kiểu Sliced (kéo giãn mà góc không bị méo)
        if (rounded) { img.sprite = Round; img.type = Image.Type.Sliced; }
        img.color = color;
        return img;
    }

    /// <summary>Tạo Text (stretch kín parent). Đặt trong layout group thì layout sẽ tự điều khiển.</summary>
    public static Text AddText(RectTransform parent, string content, int size, FontStyle style, Color color,
                               Font font, TextAnchor align = TextAnchor.MiddleCenter)
    {
        // Tạo object Text phủ kín parent rồi cấu hình font, nội dung, cỡ chữ, màu, căn lề
        var rt = NewRT("Text", parent);
        Stretch(rt, Vector2.zero, Vector2.zero);
        var t = rt.gameObject.AddComponent<Text>();
        t.font = GetFont(font);
        t.text = content;
        t.fontSize = size;
        t.fontStyle = style;
        t.color = color;
        t.alignment = align;
        // Tự xuống dòng theo chiều ngang; chiều dọc bị tràn thì vẫn hiển thị
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        // Tắt raycastTarget để chữ không chặn click của nút bên dưới
        t.raycastTarget = false;
        return t;
    }

    // Tạo 1 nút bấm bo góc có chữ: nền màu + Button + Text; khi bấm sẽ phát tiếng "click" rồi gọi hàm onClick.
    public static RectTransform MakeButton(RectTransform parent, string name, string label, Color color,
                                           Font font, int fontSize, UnityAction onClick)
    {
        // Nút gồm: nền Image + component Button + chữ ở giữa
        var rt = NewRT(name, parent);
        var img = AddImage(rt, color);
        var btn = rt.gameObject.AddComponent<Button>();
        btn.targetGraphic = img;
        // Lambda: khi bấm thì phát âm click rồi gọi onClick (?. = chỉ gọi nếu onClick khác null)
        btn.onClick.AddListener(() => { Sfx("click"); onClick?.Invoke(); });
        AddText(rt, label, fontSize, FontStyle.Bold, Color.white, font);
        return rt;
    }

    /// <summary>Thanh trượt 0..1 dựng bằng code.</summary>
    public static Slider MakeSlider(RectTransform parent, float value, UnityAction<float> onChanged)
    {
        // Dựng slider từ các phần: nền, vùng lấp đầy (fill), núm kéo (handle)
        var rt = NewRT("Slider", parent);
        var slider = rt.gameObject.AddComponent<Slider>();

        // Thanh nền (chiếm khoảng giữa theo chiều cao)
        var bg = NewRT("Background", rt);
        bg.anchorMin = new Vector2(0, 0.3f); bg.anchorMax = new Vector2(1, 0.7f);
        bg.offsetMin = Vector2.zero; bg.offsetMax = Vector2.zero;
        AddImage(bg, new Color(0, 0, 0, 0.25f));

        // Vùng fill: phần màu cam thể hiện giá trị hiện tại
        var fillArea = NewRT("Fill Area", rt);
        fillArea.anchorMin = new Vector2(0, 0.3f); fillArea.anchorMax = new Vector2(1, 0.7f);
        fillArea.offsetMin = new Vector2(30, 0); fillArea.offsetMax = new Vector2(-30, 0);
        var fill = NewRT("Fill", fillArea);
        fill.anchorMin = Vector2.zero; fill.anchorMax = Vector2.one;
        fill.offsetMin = new Vector2(-30, 0); fill.offsetMax = new Vector2(30, 0);
        AddImage(fill, Orange);

        // Vùng trượt và núm kéo
        var slideArea = NewRT("Handle Slide Area", rt);
        Stretch(slideArea, new Vector2(30, 0), new Vector2(-30, 0));
        var handle = NewRT("Handle", slideArea);
        handle.anchorMin = new Vector2(0, 0); handle.anchorMax = new Vector2(0, 1);
        handle.sizeDelta = new Vector2(64, 0);
        var handleImg = AddImage(handle, Color.white);

        // Nối các phần đã dựng vào component Slider
        slider.fillRect = fill;
        slider.handleRect = handle;
        slider.targetGraphic = handleImg;
        slider.direction = Slider.Direction.LeftToRight;
        slider.minValue = 0f; slider.maxValue = 1f;
        // SetValueWithoutNotify: đặt giá trị ban đầu mà không kích hoạt onChanged
        slider.SetValueWithoutNotify(value);
        // Đăng ký hàm được gọi mỗi khi người dùng kéo thanh trượt
        slider.onValueChanged.AddListener(onChanged);
        return slider;
    }

    // ---------- Sinh sprite ----------
    // Sinh sprite hình chữ nhật bo góc theo kích thước và bán kính cho trước.
    private static Sprite MakeRoundedSprite(int size, int radius)
    {
        // Tạo texture rỗng và mảng pixel để tự vẽ hình
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        var px = new Color32[size * size];
        // Duyệt từng pixel của texture
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                // Tìm điểm gần nhất trong vùng lõi hình chữ nhật (bỏ phần góc) bằng cách kẹp toạ độ vào [radius, size - radius]
                float cx = Mathf.Clamp(x + 0.5f, radius, size - radius);
                float cy = Mathf.Clamp(y + 0.5f, radius, size - radius);
                // Khoảng cách từ pixel đến điểm đó: bằng 0 ở phần giữa, tăng dần ở vùng góc
                float dist = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
                // Alpha: trong bán kính = 1, ngoài bán kính = 0; +0.5 làm mềm viền (khử răng cưa)
                float a = Mathf.Clamp01(radius - dist + 0.5f);
                // Đổi (x, y) thành chỉ số mảng 1 chiều: y * size + x
                px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        }
        // Ghi mảng pixel vào texture
        tex.SetPixels32(px);
        tex.Apply();
        // Tạo Sprite từ texture; border = radius để dùng được kiểu Sliced (9-slice)
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
            SpriteMeshType.FullRect, new Vector4(radius, radius, radius, radius));
    }

    // Sinh sprite hình ngôi sao theo kích thước cho trước.
    private static Sprite MakeStarSprite(int size)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;

        // 10 đỉnh của ngôi sao 5 cánh
        var pts = new Vector2[10];
        // c = tâm ảnh; rOut/rIn = bán kính đỉnh ngoài/đỉnh trong của ngôi sao
        float c = size * 0.5f, rOut = size * 0.48f, rIn = size * 0.20f;
        for (int i = 0; i < 10; i++)
        {
            // Góc của mỗi đỉnh: bắt đầu từ 90° (hướng lên), mỗi đỉnh cách nhau 36°
            float ang = Mathf.Deg2Rad * (90f + i * 36f);
            // Đỉnh chẵn nằm ở bán kính ngoài, đỉnh lẻ ở bán kính trong (xen kẽ tạo hình cánh sao)
            float r = (i % 2 == 0) ? rOut : rIn;
            // Đổi toạ độ cực (góc, bán kính) sang toạ độ pixel bằng cos/sin; trừ một chút để sao cân giữa ảnh
            pts[i] = new Vector2(c + Mathf.Cos(ang) * r, c + Mathf.Sin(ang) * r * 1f - size * 0.03f);
        }

        var px = new Color32[size * size];
        // Duyệt từng pixel: nằm trong đa giác thì trắng đặc, ngoài thì trong suốt (toán tử ?:)
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
                px[y * size + x] = PointInPoly(pts, x + 0.5f, y + 0.5f)
                    ? new Color32(255, 255, 255, 255)
                    : new Color32(255, 255, 255, 0);
        // Ghi pixel vào texture
        tex.SetPixels32(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
    }

    // Kiểm tra điểm (x, y) có nằm trong đa giác p hay không; trả về true/false.
    private static bool PointInPoly(Vector2[] p, float x, float y)
    {
        // Thuật toán ray casting: bắn tia ngang từ điểm, mỗi lần cắt một cạnh thì đảo inside; số lần lẻ = nằm trong
        bool inside = false;
        // Duyệt từng cạnh (i, j) với j là đỉnh liền trước i
        for (int i = 0, j = p.Length - 1; i < p.Length; j = i++)
        {
            // Nếu cạnh bắc qua độ cao y và giao điểm nằm bên phải điểm đang xét thì đảo trạng thái inside
            if (((p[i].y > y) != (p[j].y > y)) &&
                (x < (p[j].x - p[i].x) * (y - p[i].y) / (p[j].y - p[i].y) + p[i].x))
                inside = !inside;
        }
        return inside;
    }
}
