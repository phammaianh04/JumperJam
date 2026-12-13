using UnityEngine;

public class FirstScript : MonoBehaviour
{
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    // Unity tự gọi 1 lần trước khung hình đầu tiên: in ra dòng log.
    void Start()
    {
        // In chữ ra cửa sổ Console của Unity.
        Debug.Log("Tôi là dev");
    }

    // Update is called once per frame
    // Unity tự gọi mỗi khung hình: in ra thời gian giữa 2 khung hình.
    void Update()
    {
        // Time.deltaTime = số giây giữa khung hình trước và khung hình này.
        Debug.Log(Time.deltaTime);
    }
}
