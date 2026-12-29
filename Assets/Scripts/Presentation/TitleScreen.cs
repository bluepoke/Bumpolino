using System.Collections;
using System.Linq;
using Bumpolino.Controls;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using static Bumpolino.Presentation.Elements;

namespace Bumpolino.Presentation
{
    /// <summary>
    /// The first thing to be seen after the game was started. Behind the title, Bots race on one of the Tracks until
    /// somebody presses a button, which leads to the menu.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class TitleScreen : MonoBehaviour
    {
        const float SecondsPerBlink = 2f;
        const float LeastVisible = 0.1f;

        [SerializeField, Tooltip("The names of the scenes")] string[] tracks;

        Label press;
        bool isTrackThere;
        bool isPressed;

        IEnumerator Start()
        {
            var root = GetComponent<UIDocument>().rootVisualElement;
            press = root.Q<Label>("press");
            press.text = Texts.Get("title.press");
            root.Q<Label>("version").text = Texts.Get("title.version", Application.version);
            // The Track takes the place of everything else.
            DontDestroyOnLoad(gameObject);
            SceneManager.sceneLoaded += Arrive;
            // The title is there before it takes a moment to load the Track.
            yield return null;
            RaceSetup.Current = RaceSetup.ForShow(tracks[Random.Range(0, tracks.Length)]);
            yield return SceneManager.LoadSceneAsync(RaceSetup.Current.Options.Track);
            isTrackThere = true;
        }

        void OnDestroy() => SceneManager.sceneLoaded -= Arrive;

        void Update()
        {
            // Stays readable for most of the time.
            press.style.opacity = Mathf.Clamp(0.75f + Mathf.Cos(Time.unscaledTime * 2f * Mathf.PI / SecondsPerBlink), LeastVisible, 1f);
            isPressed |= IsAnythingPressed();
            if (!isPressed || !isTrackThere) return;
            enabled = false;
            // As if there had been no Race yet.
            RaceSetup.Current = null;
            RaceSetup.GoToMenu();
        }

        void Arrive(Scene scene, LoadSceneMode mode)
        {
            if (scene.name == RaceSetup.Menu)
            {
                gameObject.SetActive(false);
                Destroy(gameObject);
                return;
            }
            foreach (var display in FindObjectsByType<UIDocument>())
                if (display.gameObject != gameObject) Show(display.rootVisualElement, false);
        }

        static bool IsAnythingPressed() =>
            Keyboard.current is { } keyboard && keyboard.anyKey.wasPressedThisFrame
            // The directions of a stick count as buttons too, but it may just be worn out.
            || Gamepad.all.Any(gamepad => gamepad.allControls.Any(control => control is ButtonControl { wasPressedThisFrame: true } && control.parent is not StickControl));
    }
}
