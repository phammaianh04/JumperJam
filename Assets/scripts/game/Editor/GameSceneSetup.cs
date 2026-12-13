// Chỉ biên dịch khi chạy trong Unity Editor (bản build game sẽ bỏ qua file này)
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Menu: Jumper Jam > Game > Thêm GameController vào scene đang mở (mở GameScene rồi bấm).</summary>
public static class GameSceneSetup
{
    // Lệnh trên menu Editor: thêm đối tượng GameController (và các thành phần cần thiết) vào scene đang mở.
    [MenuItem("Jumper Jam/Game/Thêm GameController vào scene đang mở")]
    public static void AddController()
    {
        // Tìm GameManager có sẵn trong scene để tránh thêm trùng
        var existing = Object.FindFirstObjectByType<GameManager>();
        // Nếu đã có thì chỉ chọn nó trong Hierarchy, báo log rồi thoát
        if (existing != null)
        {
            Selection.activeObject = existing.gameObject;
            Debug.Log("[Game] Scene da co GameController.");
            return;
        }

        // Chưa có: tạo GameObject rỗng tên GameController
        var go = new GameObject("GameController");
        // Đăng ký Undo để người dùng có thể Ctrl+Z
        Undo.RegisterCreatedObjectUndo(go, "Them GameController");
        // ObjectFactory.AddComponent: thêm component đúng cách trong Editor (có hỗ trợ Undo)
        var sprites = ObjectFactory.AddComponent<GameSprites>(go);
        // Tự gắn sprite vào các field theo tên
        sprites.AutoAssign();
        // Thêm GameManager để điều phối ván chơi
        ObjectFactory.AddComponent<GameManager>(go);

        // Đánh dấu scene đã thay đổi để Unity nhắc lưu
        EditorSceneManager.MarkSceneDirty(go.scene);
        // Chọn đối tượng vừa tạo trong Hierarchy
        Selection.activeObject = go;
        Debug.Log("[Game] Da them GameController. Bam Play de choi thu (nho Main Camera co tag MainCamera).");
    }
}
#endif
