using UnityEngine;
using UnityEngine.Events;

namespace UIStack
{
    /// <summary>
    /// 라우터가 계산한 입력 설정과 일시정지를 게임에 반영한다. 반영할 것을 인스펙터에서 고른다.
    /// 게임이 시간이나 소리를 직접 관리하면 해당 옵션을 끄고 이벤트로 연결한다.
    /// Input System 액션 맵 전환은 <c>UIInputModeActionMaps</c>가 한다.
    ///
    /// timeScale과 AudioListener.pause는 다른 시스템(히트스톱, 컷신, 다른 일시정지)과 함께 쓰는 전역 값이다.
    /// 그래서 "내가 바꾼 것만 되돌린다":
    ///  - 멈출 때 이미 멈춰 있었으면(timeScale 0, pause true) 손대지 않고, 풀 때도 손대지 않는다.
    ///  - 멈춘 동안 다른 시스템이 값을 바꿨으면 풀 때 덮어쓰지 않는다.
    ///  - 꺼지거나 라우터가 먼저 사라져도 내가 건 정지는 푼다.
    /// </summary>
    public sealed class UIGameBridge : MonoBehaviour
    {
        [Tooltip("비워 두면 부모 → 씬 순서로 찾는다")]
        [SerializeField] UIRouter router;

        [Header("일시정지")]
        [Tooltip("멈출 때 Time.timeScale을 0으로, 풀 때 원래 값으로. 게임이 timeScale을 따로 쓰면(히트스톱 등) 끄고 이벤트를 쓴다")]
        [SerializeField] bool pauseTimeScale = true;

        [Tooltip("멈출 때 AudioListener.pause. Unity 오디오만 멈춘다(Wwise·FMOD는 이벤트로)")]
        [SerializeField] bool pauseAudioListener;

        [Header("입력")]
        [Tooltip("입력 설정의 커서 모드를 Cursor.visible / lockState에 적용한다")]
        [SerializeField] bool applyCursor = true;

        [Header("이벤트")]
        [SerializeField] UnityEvent<bool> pauseChanged = new UnityEvent<bool>();
        [SerializeField] UnityEvent<UIInputMode> inputModeChanged = new UnityEvent<UIInputMode>();

        bool paused;
        bool ownsTimeScale;       // 내가 timeScale을 0으로 만들었다
        float savedTimeScale = 1f;
        bool ownsAudioPause;      // 내가 AudioListener.pause를 켰다

        public bool PauseTimeScale
        {
            get => pauseTimeScale;
            set => pauseTimeScale = value;
        }

        public bool PauseAudioListener
        {
            get => pauseAudioListener;
            set => pauseAudioListener = value;
        }

        public bool ApplyCursor
        {
            get => applyCursor;
            set => applyCursor = value;
        }

        public UnityEvent<bool> OnPauseChanged => pauseChanged;
        public UnityEvent<UIInputMode> OnInputModeChanged => inputModeChanged;

        void OnEnable()
        {
            if (router == null) router = UIRouter.Find(this);
            if (router == null)
            {
                Debug.LogError($"[UIStack] {name}: 씬에 UIRouter가 없다.", this);
                return;
            }
            router.PauseChanged += SetPaused;
            router.InputConfigChanged += ApplyInput;
            ApplyInput(router.InputConfig);
            SetPaused(router.PausesGame);
        }

        void OnDisable()
        {
            if (router != null)
            {
                router.PauseChanged -= SetPaused;
                router.InputConfigChanged -= ApplyInput;
            }
            SetPaused(false); // 라우터가 먼저 파괴됐어도 내가 건 정지는 푼다
        }

        void SetPaused(bool value)
        {
            if (paused == value) return;
            paused = value;

            if (value)
            {
                if (pauseTimeScale && Time.timeScale > 0f)
                {
                    savedTimeScale = Time.timeScale;
                    Time.timeScale = 0f;
                    ownsTimeScale = true;
                }
                if (pauseAudioListener && !AudioListener.pause)
                {
                    AudioListener.pause = true;
                    ownsAudioPause = true;
                }
            }
            else
            {
                // 옵션을 멈춘 동안 껐어도 내가 건 것은 푼다. 그 사이 다른 시스템이 바꿨으면 그 값을 존중한다.
                if (ownsTimeScale && Time.timeScale == 0f) Time.timeScale = savedTimeScale;
                if (ownsAudioPause && AudioListener.pause) AudioListener.pause = false;
                ownsTimeScale = false;
                ownsAudioPause = false;
            }

            pauseChanged.Invoke(value);
        }

        void ApplyInput(UIInputConfig config)
        {
            if (applyCursor)
            {
                switch (config.Cursor)
                {
                    case UICursorMode.Visible:
                        Cursor.lockState = CursorLockMode.None;
                        Cursor.visible = true;
                        break;
                    case UICursorMode.Hidden:
                        Cursor.lockState = CursorLockMode.None;
                        Cursor.visible = false;
                        break;
                    case UICursorMode.Locked:
                        Cursor.lockState = CursorLockMode.Locked;
                        Cursor.visible = false;
                        break;
                }
            }
            inputModeChanged.Invoke(config.Mode);
        }
    }
}
