using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace WebsiteMOTD
{
    /// <summary>What the cinema needs from the scene: work for the next frame, and a call every frame.</summary>
    internal sealed class CinemaRunner : MonoBehaviour
    {
        private static CinemaRunner instance;
        private readonly Queue<Action> queued = new Queue<Action>();

        public static event Action Ticked;

        /// <summary>At the end of the frame, once everything in it has moved.</summary>
        public static event Action LateTicked;

        public static void Create()
        {
            if (instance) return;
            var host = new GameObject("MOTD Cinema") { hideFlags = HideFlags.HideAndDontSave };
            DontDestroyOnLoad(host);
            instance = host.AddComponent<CinemaRunner>();
        }

        public static void Remove()
        {
            Ticked = null;
            LateTicked = null;
            if (instance) Destroy(instance.gameObject);
            instance = null;
        }

        public static void NextFrame(Action action)
        {
            if (instance) instance.queued.Enqueue(action);
        }

        public static Coroutine Run(IEnumerator routine) => instance ? instance.StartCoroutine(routine) : null;

        public static void Stop(Coroutine routine)
        {
            if (instance && routine != null) instance.StopCoroutine(routine);
        }

        private void Update()
        {
            // Only what was queued before this frame: an action may queue another.
            for (int left = queued.Count; left > 0; left--) Guard(queued.Dequeue());
            Tell(Ticked);
        }

        private void LateUpdate() => Tell(LateTicked);

        private static void Tell(Action ticked)
        {
            if (ticked == null) return;
            foreach (Action tick in ticked.GetInvocationList()) Guard(tick);
        }

        private static string lastError;

        private static void Guard(Action action)
        {
            try { action(); }
            catch (Exception e)
            {
                // The same one every frame would fill the log.
                string error = e.ToString();
                if (error == lastError) return;
                lastError = error;
                Plugin.LogError("Cinema: " + error);
            }
        }
    }
}
