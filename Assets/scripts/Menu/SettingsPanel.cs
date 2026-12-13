using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Bảng cài đặt âm lượng (Nhạc nền + Hiệu ứng). Giá trị lưu trong SaveManager.
/// AudioManager muốn áp dụng thì đọc SaveManager.Instance.Data.musicVolume / sfxVolume
/// hoặc lắng nghe SaveManager.SettingsChanged.
/// </summary>
public class SettingsPanel : UIPanel
{
    private Slider musicSlider, sfxSlider;
    private RectTransform tiltBtn;

    // Tiêu đề hiển thị của bảng.
    protected override string Title => "CÀI ĐẶT";
    // Góc dưới-trái của bảng (tỉ lệ theo màn hình).
    protected override Vector2 AnchorMin => new Vector2(0.06f, 0.28f);
    // Góc trên-phải của bảng (tỉ lệ theo màn hình).
    protected override Vector2 AnchorMax => new Vector2(0.94f, 0.72f);

    // Dựng nội dung bên trong bảng: các thanh trượt âm lượng và hàng chỉnh nghiêng.
    protected override void BuildBody(RectTransform body)
    {
        // Xếp các hàng cài đặt theo chiều dọc, căn giữa.
        var v = body.gameObject.AddComponent<VerticalLayoutGroup>();
        v.spacing = 20;
        v.childAlignment = TextAnchor.MiddleCenter;
        v.childControlWidth = true;
        v.childControlHeight = true;
        v.childForceExpandWidth = true;
        v.childForceExpandHeight = false;

        var d = SaveManager.Instance.Data;
        // Tạo hàng âm lượng; truyền hàm lưu giá trị của SaveManager làm callback khi kéo thanh trượt.
        musicSlider = BuildRow(body, "Nhạc nền", d.musicVolume, SaveManager.Instance.SetMusicVolume);
        sfxSlider = BuildRow(body, "Hiệu ứng", d.sfxVolume, SaveManager.Instance.SetSfxVolume);

        // Thêm hàng bật/tắt nghiêng rồi cập nhật chữ/màu nút theo giá trị hiện tại.
        BuildTiltRow(body);
        RefreshTilt();
    }

    // Được gọi mỗi khi bảng sắp mở: nạp giá trị cài đặt hiện tại lên giao diện.
    protected override void OnOpening()
    {
        var d = SaveManager.Instance.Data;
        // SetValueWithoutNotify: đặt giá trị mà không kích hoạt callback (tránh lưu lại không cần thiết).
        musicSlider.SetValueWithoutNotify(d.musicVolume);
        sfxSlider.SetValueWithoutNotify(d.sfxVolume);
        RefreshTilt();
    }

    // Được gọi khi bảng đã đóng: lưu lại các thiết lập.
    protected override void OnClosed()
    {
        SaveManager.Instance.Save();
    }

    // Tạo một hàng gồm nhãn và thanh trượt; gọi onChanged khi giá trị đổi. Trả về Slider.
    private Slider BuildRow(RectTransform parent, string label, float value, UnityEngine.Events.UnityAction<float> onChanged)
    {
        // Hàng dọc gồm nhãn ở trên và thanh trượt ở dưới.
        var row = UIFactory.NewRT("Row_" + label, parent);
        var v = row.gameObject.AddComponent<VerticalLayoutGroup>();
        v.spacing = 4;
        v.childControlWidth = true;
        v.childControlHeight = true;
        v.childForceExpandWidth = true;
        v.childForceExpandHeight = false;

        // Ô chứa nhãn của hàng.
        var textRT = UIFactory.NewRT("LabelBox", row);
        var textLE = textRT.gameObject.AddComponent<LayoutElement>();
        textLE.preferredHeight = 50;
        UIFactory.AddText(textRT, label, 38, FontStyle.Bold, UIFactory.Title, font, TextAnchor.MiddleLeft);

        // Thanh trượt; onChanged được gọi mỗi khi giá trị đổi.
        var slider = UIFactory.MakeSlider(row, value, onChanged);
        var le = slider.gameObject.AddComponent<LayoutElement>();
        le.preferredHeight = 70;
        return slider;
    }

    // Tạo hàng cài đặt điều khiển nghiêng (tilt).
    private void BuildTiltRow(RectTransform parent)
    {
        // Hàng dọc gồm nhãn, nút bật/tắt và dòng gợi ý.
        var row = UIFactory.NewRT("Row_Tilt", parent);
        var v = row.gameObject.AddComponent<VerticalLayoutGroup>();
        v.spacing = 4;
        v.childControlWidth = true;
        v.childControlHeight = true;
        v.childForceExpandWidth = true;
        v.childForceExpandHeight = false;

        var textRT = UIFactory.NewRT("LabelBox", row);
        textRT.gameObject.AddComponent<LayoutElement>().preferredHeight = 50;
        UIFactory.AddText(textRT, "Nghiêng điện thoại", 38, FontStyle.Bold, UIFactory.Title, font, TextAnchor.MiddleLeft);

        // Nút bật/tắt: bấm thì đảo giá trị tiltEnabled (toán tử !) rồi cập nhật giao diện.
        tiltBtn = UIFactory.MakeButton(row, "TiltToggle", "", UIFactory.Green, font, 40, () =>
        {
            var sm = SaveManager.Instance;
            sm.SetTiltEnabled(!sm.Data.tiltEnabled);
            RefreshTilt();
        });
        tiltBtn.gameObject.AddComponent<LayoutElement>().preferredHeight = 90;

        // Dòng gợi ý cách điều khiển.
        var hintRT = UIFactory.NewRT("Hint", row);
        hintRT.gameObject.AddComponent<LayoutElement>().preferredHeight = 90;
        UIFactory.AddText(hintRT, "Tắt: chỉ chạm nửa trái/phải màn hình.\nBật: dùng cả chạm và nghiêng.",
            28, FontStyle.Normal, UIFactory.Body, font, TextAnchor.UpperLeft);
    }

    // Cập nhật lại giao diện hàng nghiêng theo giá trị hiện tại.
    private void RefreshTilt()
    {
        bool on = SaveManager.Instance.Data.tiltEnabled;
        // Bật: màu xanh; tắt: màu khóa (xám).
        tiltBtn.GetComponent<Image>().color = on ? UIFactory.Green : UIFactory.Locked;
        // Toán tử a ? b : c chọn chữ theo trạng thái bật/tắt.
        tiltBtn.GetComponentInChildren<Text>().text = on ? "ĐANG BẬT" : "ĐANG TẮT";
    }
}
