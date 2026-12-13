using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Bảng tạm dừng: Tiếp tục / Chơi lại / Về menu. Đóng bảng (X, Esc, bấm ra ngoài) = tiếp tục.</summary>
public class PausePanel : UIPanel
{
    public event Action Resumed, Restart, Menu;

    private bool actionTaken;

    // Tiêu đề của bảng.
    protected override string Title => "TẠM DỪNG";
    // Góc dưới-trái của bảng (tỉ lệ theo màn hình).
    protected override Vector2 AnchorMin => new Vector2(0.12f, 0.32f);
    // Góc trên-phải của bảng (tỉ lệ theo màn hình).
    protected override Vector2 AnchorMax => new Vector2(0.88f, 0.68f);

    // Dựng phần thân bảng: 3 nút Tiếp tục, Chơi lại, Về menu.
    protected override void BuildBody(RectTransform body)
    {
        // Xếp các nút theo chiều dọc, giãn đều chiều rộng và chiều cao
        var v = body.gameObject.AddComponent<VerticalLayoutGroup>();
        v.spacing = 22;
        v.childControlWidth = true;
        v.childControlHeight = true;
        v.childForceExpandWidth = true;
        v.childForceExpandHeight = true;

        // Tiếp tục: chỉ đóng bảng, OnClosed sẽ gọi Resumed (lambda () => ... là hàm ẩn danh chạy khi bấm)
        UIFactory.MakeButton(body, "Resume", "TIẾP TỤC", UIFactory.Green, font, 46, () => Close());
        // Chơi lại / Về menu: đi qua Act để đánh dấu đã chọn hành động
        UIFactory.MakeButton(body, "Restart", "CHƠI LẠI", UIFactory.Orange, font, 46, () => Act(Restart));
        UIFactory.MakeButton(body, "Menu", "VỀ MENU", UIFactory.Red, font, 46, () => Act(Menu));
    }

    // Đánh dấu đã chọn hành động, đóng bảng rồi gọi hành động đó (Chơi lại / Về menu).
    private void Act(Action a)
    {
        // Đặt cờ để OnClosed không coi là Tiếp tục
        actionTaken = true;
        // Đóng bảng (sẽ kích hoạt OnClosed)
        Close();
        // Gọi hành động nếu có người đăng ký (kiểm tra null)
        if (a != null) a();
    }

    // Khi bảng đóng: nếu người chơi không chọn hành động nào thì coi như Tiếp tục (gọi Resumed).
    protected override void OnClosed()
    {
        // Không chọn hành động nào (đóng bằng X/Esc/bấm ra ngoài) và có người đăng ký thì báo Resumed
        if (!actionTaken && Resumed != null) Resumed();
        // Đặt lại cờ cho lần mở sau
        actionTaken = false;
    }
}
