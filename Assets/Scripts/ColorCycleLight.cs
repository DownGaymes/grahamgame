using UnityEngine;

[RequireComponent(typeof(Light))]
public class ColorCycleLight : MonoBehaviour
{
    public Color[] colors = new Color[]
    {
        Color.red,
        Color.yellow,
        Color.green,
        Color.cyan,
        Color.blue,
        Color.magenta
    };

    [Tooltip("Время перехода между цветами (сек)")]
    public float transitionTime = 1f;

    private Light _light;
    private int _currentIndex = 0;
    private float _timer = 0f;

    void Awake()
    {
        _light = GetComponent<Light>();
        if (colors.Length > 0)
            _light.color = colors[0];
    }

    void Update()
    {
        if (colors.Length < 2) return;

        _timer += Time.deltaTime;
        float t = _timer / transitionTime;

        int nextIndex = (_currentIndex + 1) % colors.Length;
        _light.color = Color.Lerp(colors[_currentIndex], colors[nextIndex], t);

        if (t >= 1f)
        {
            _timer = 0f;
            _currentIndex = nextIndex;
        }
    }
}