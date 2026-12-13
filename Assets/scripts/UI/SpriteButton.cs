using System;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// Cho các nút dạng SpriteRenderer + BoxCollider2D (nut_bat_dau_0, nut_chon_che_do_nhan_0...)
/// nhận được cú click qua EventSystem. Cần Physics2DRaycaster trên Main Camera.
/// </summary>
public class SpriteButton : MonoBehaviour, IPointerClickHandler
{
    public Action Clicked;
    /// <summary>Trả về false để chặn click (vd: đang mở một panel).</summary>
    public Func<bool> CanClick;

    // Unity gọi khi người dùng bấm vào nút; chạy hành động onClick nếu được phép bấm.
    public void OnPointerClick(PointerEventData eventData)
    {
        // Nếu có điều kiện chặn và nó trả về false thì bỏ qua cú click
        if (CanClick != null && !CanClick()) return;
        // Phát âm thanh click rồi báo cho bên đăng ký
        UIFactory.Sfx("click");
        Clicked?.Invoke();
    }

    // Gắn SpriteButton vào GameObject với hành động onClick và điều kiện canClick; trả về component vừa gắn.
    public static SpriteButton Attach(GameObject go, Action onClick, Func<bool> canClick = null)
    {
        // Không có GameObject thì không gắn gì
        if (go == null) return null;
        // Dùng lại SpriteButton nếu đã có sẵn, tránh gắn trùng
        var b = go.GetComponent<SpriteButton>();
        if (b == null) b = go.AddComponent<SpriteButton>();
        // Lưu hành động khi bấm và điều kiện cho phép bấm
        b.Clicked = onClick;
        b.CanClick = canClick;
        return b;
    }
}
