using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
using Unity.XR.CoreUtils;
#if UNITY_ANDROID && !UNITY_EDITOR
using UnityEngine.Android;
#endif

namespace Thoughtss
{
    public sealed class ThoughtsApp : MonoBehaviour
    {
        [SerializeField] private Font font = null;
        [SerializeField] private TextAsset phrases = null;

        private enum Mode { Menu, Live, Demo, Progress }

        private readonly FaceReactions reactions = new();
        private readonly AndroidExpression expressions = new();
        private readonly ReactionProgress progress = new();
        private MemePhrases memes;
        private ThoughtsView view;
        private Mode mode;
        private GameObject session;
        private GameObject rig;
        private Camera arCamera;
        private Camera fallback;
        private ARCameraManager cameraManager;
        private ARFaceManager faces;
        private TrackableId faceId;
        private bool hasFace;
        private bool showedReaction;
        private Reaction displayed;
        private float lastSeen;
        private readonly FaceStickerPose stickerPose = new();
        private bool photoPending;
        private float photoMessageUntil;

        private void Awake()
        {
            Application.targetFrameRate = 60;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            fallback = new GameObject("Background Camera", typeof(Camera)).GetComponent<Camera>();
            fallback.transform.SetParent(transform, false);
            fallback.clearFlags = CameraClearFlags.SolidColor;
            fallback.backgroundColor = new Color32(19, 17, 26, 255);
            fallback.cullingMask = 0;
            fallback.depth = -10;
            memes = new MemePhrases(phrases);
            view = new ThoughtsView(transform, font, StartLive, OpenDemo, OpenProgress, OpenMenu, TakePhoto);
            view.DemoReaction += ShowDemo;
            OpenMenu();
        }

        private void OpenMenu()
        {
            StopCamera();
            mode = Mode.Menu;
            view.ShowMenu();
        }

        private void OpenDemo()
        {
            StopCamera();
            mode = Mode.Demo;
            view.ShowCamera(true);
            ShowDemo(Reaction.Neutral);
        }

        private void OpenProgress()
        {
            StopCamera();
            mode = Mode.Progress;
            view.ShowProgress(progress.Achievements, progress.TodayQuests);
        }

        private void ShowDemo(Reaction reaction)
        {
            if (mode != Mode.Demo)
                return;

            view.SetPhrase(MemePhrases.Label(reaction).ToUpperInvariant(), memes.Next(reaction));
            view.PlacePhrase(new Vector2(0.5f, 0.72f));
        }

        private void StartLive()
        {
            mode = Mode.Live;
            view.ShowCamera(false);
#if UNITY_ANDROID && !UNITY_EDITOR
            if (Permission.HasUserAuthorizedPermission(Permission.Camera))
            {
                ActivateCamera();
                return;
            }

            var callbacks = new PermissionCallbacks();
            callbacks.PermissionGranted += _ =>
            {
                if (mode == Mode.Live)
                    ActivateCamera();
            };
            callbacks.PermissionDenied += _ =>
            {
                if (mode == Mode.Live)
                    view.SetStatus("Разреши доступ к камере в настройках или открой демо.");
            };
            view.SetStatus("Разреши доступ к камере.");
            Permission.RequestUserPermission(Permission.Camera, callbacks);
#else
            view.SetStatus("Камера AR доступна на Android с ARCore. Здесь можно открыть демо.");
#endif
        }

        private void ActivateCamera()
        {
            if (rig == null)
                CreateRig();

            expressions.Start();
            Recalibrate();
            view.SetStatus("Запускаем ARCore…");
            session.SetActive(true);
            fallback.enabled = false;
            cameraManager.frameReceived += OnCameraFrame;
            rig.SetActive(true);
        }

        private void CreateRig()
        {
            session = new GameObject("AR Session");
            session.transform.SetParent(transform, false);
            session.SetActive(false);
            session.AddComponent<ARSession>().attemptUpdate = true;
            session.AddComponent<ARInputManager>();

            rig = new GameObject("XR Origin");
            rig.transform.SetParent(transform, false);
            rig.SetActive(false);
            var origin = rig.AddComponent<XROrigin>();

            var offset = new GameObject("Camera Offset");
            offset.transform.SetParent(rig.transform, false);

            var cameraObject = new GameObject("AR Camera");
            cameraObject.transform.SetParent(offset.transform, false);
            cameraObject.tag = "MainCamera";
            arCamera = cameraObject.AddComponent<Camera>();
            arCamera.clearFlags = CameraClearFlags.SolidColor;
            arCamera.backgroundColor = new Color32(19, 17, 26, 255);
            arCamera.nearClipPlane = 0.05f;
            arCamera.farClipPlane = 30f;

            var driver = cameraObject.AddComponent<TrackedPoseDriver>();
            var position = new InputAction("Position", binding: "<HandheldARInputDevice>/devicePosition",
                expectedControlType: "Vector3");
            var rotation = new InputAction("Rotation", binding: "<HandheldARInputDevice>/deviceRotation",
                expectedControlType: "Quaternion");
            driver.positionInput = new InputActionProperty(position);
            driver.rotationInput = new InputActionProperty(rotation);
            driver.ignoreTrackingState = true;

            origin.CameraFloorOffsetObject = offset;
            origin.Camera = arCamera;
            origin.CameraYOffset = 0;

            cameraManager = cameraObject.AddComponent<ARCameraManager>();
            cameraManager.requestedFacingDirection = CameraFacingDirection.User;
            cameraManager.requestedBackgroundRenderingMode = CameraBackgroundRenderingMode.AfterOpaques;
            cameraObject.AddComponent<ARCameraBackground>();

            faces = rig.AddComponent<ARFaceManager>();
            faces.requestedMaximumFaceCount = 1;
        }

        private void OnCameraFrame(ARCameraFrameEventArgs frame) => view.Preview.ReadFrame(cameraManager, frame);

        private void TakePhoto()
        {
            if (mode != Mode.Live || photoPending || !view.Preview.HasFrame)
                return;

            var sticker = view.GetPhotoSticker();
            byte[] png = view.Preview.CapturePng();
            if (png == null)
                return;

            photoPending = true;
            view.SetShutterReady(false);
            GalleryPhoto.Save(png, sticker.label.ToUpperInvariant(), sticker.phrase, sticker.corners, message =>
            {
                photoPending = false;
                if (mode == Mode.Live)
                {
                    photoMessageUntil = Time.unscaledTime + 2.8f;
                    view.SetStatus(message);
                }
            });
        }

        private void OnDestroy()
        {
            expressions.Stop();
            view?.Release();
        }


        private void StopCamera()
        {
            if (cameraManager != null)
                cameraManager.frameReceived -= OnCameraFrame;
            expressions.Stop();
            view.Preview.ResetFrame();
            photoMessageUntil = 0;
            fallback.enabled = true;
            if (session != null)
                session.SetActive(false);
            if (rig != null)
                rig.SetActive(false);
        }

        private void Recalibrate()
        {
            reactions.Reset();
            expressions.Reset();
            stickerPose.Reset();
            hasFace = false;
            showedReaction = false;
            view.HidePhrase();
        }

        private void SetCameraStatus(string message)
        {
            if (Time.unscaledTime >= photoMessageUntil)
                view.SetStatus(message);
        }

        private void LateUpdate()
        {
            if (mode != Mode.Live || rig == null || !rig.activeSelf)
                return;

            view.SetShutterReady(view.Preview.HasFrame && !photoPending);
            var state = ARSession.state;
            if (state != ARSessionState.SessionTracking && state != ARSessionState.SessionInitializing)
            {
                view.HidePhrase();
                SetCameraStatus(state switch
                {
                    ARSessionState.Unsupported => "На этом телефоне ARCore недоступен. Попробуй демо.",
                    ARSessionState.NeedsInstall or ARSessionState.Installing =>
                        "Установи или обнови Google Play Services for AR.",
                    _ => "Подключаем камеру…"
                });
                return;
            }

            ARFace face = FindFace();
            if (face == null)
            {
                view.HidePhrase();
                if (hasFace && Time.unscaledTime - lastSeen > 0.6f)
                    Recalibrate();

                SetCameraStatus(faces.subsystem == null
                    ? "Трекинг лица недоступен. Попробуй демо."
                    : "Помести лицо в кадр.");
                return;
            }

            if (!hasFace || face.trackableId != faceId)
            {
                Recalibrate();
                faceId = face.trackableId;
                hasFace = true;
            }

            lastSeen = Time.unscaledTime;
            var mesh = face.vertices;
            if (!mesh.IsCreated || mesh.Length != 468)
            {
                view.HidePhrase();
                SetCameraStatus("Получаем сетку лица…");
                return;
            }

            bool projected = stickerPose.TryProject(arCamera, face.transform, mesh[FaceReactions.Forehead],
                Time.unscaledDeltaTime, out var quad);
            float slope = projected && view.TiltEnabled ? view.TiltSlope(quad) : 0f;
            float pitch = Vector3.Dot(face.transform.up, -arCamera.transform.forward);
            reactions.Observe(mesh, Mathf.Min(Time.unscaledDeltaTime, 0.05f), slope, pitch);
            int model = expressions.Read(arCamera, view.Preview, face.transform, mesh);
            bool fallback = model == AndroidExpression.Unavailable;
            bool tilt = view.TiltEnabled && reactions.Ready && reactions.ActiveTilt;
            if (!tilt && model < 0 && !(fallback && reactions.Ready))
            {
                view.HidePhrase();
                SetCameraStatus(fallback ? "Резервный режим · посмотри прямо." :
                    model == AndroidExpression.Outside ? "Держи лицо в центре кадра." : "Запускаем модель…");
                return;
            }
            Reaction current = tilt || fallback ? reactions.Current : (Reaction)model;

            if (!projected)
            {
                view.HidePhrase();
                return;
            }

            if (!showedReaction || current != displayed)
            {
                displayed = current;
                view.SetPhrase(MemePhrases.Label(displayed).ToUpperInvariant(), memes.Next(displayed));

                if (showedReaction)
                    progress.Record(displayed);

                showedReaction = true;
            }

            view.PlaceFaceSticker(quad);
            SetCameraStatus(fallback ? "Резервный режим · по точкам лица" :
                tilt ? "Управление наклоном" : "Модель · на устройстве");
        }

        private ARFace FindFace()
        {
            foreach (var face in faces.trackables)
            {
                if (face.trackingState == TrackingState.Tracking)
                    return face;
            }

            return null;
        }
    }
}
