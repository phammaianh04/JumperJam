using UnityEngine;

public class SceneMusic : MonoBehaviour
{
    [SerializeField] private string musicName = "bgm_gameplay_day";
    [SerializeField] private bool loop = true;

    // Unity tự gọi trước khung hình đầu tiên: phát nhạc nền của scene này.
    void Start()
    {
        // Scene chưa có AudioManager thì báo lỗi và dừng.
        if (AudioManager.Instance == null)
        {
            Debug.LogError("[SceneMusic] Scene chua co AudioManager!");
            return;
        }
        // Phát nhạc theo tên đã đặt, loop = có lặp lại hay không.
        AudioManager.Instance.PlayMusic(musicName, loop);
    }
}