using System;
using System.Globalization;
using BepInEx.Logging;
using UnityEngine;
using UnityEngine.AI;

namespace AetherialEndeavorsFixes
{
    // Read-only follow-up to Unity's unnamed navigation errors. Never moves,
    // enables, disables or warps an agent. Runs only after that specific error.
    public sealed class NavigationDiagnostics : MonoBehaviour
    {
        public ManualLogSource Log;
        bool pending;
        bool earlyPending;
        string origin;
        float due;
        int warnings;
        // Unity may supply an allocation trace only at the first warning in a burst.
        // Record loading context once, without changing allocator settings or masking the warning.
        int tempWarnings;
        float tempDue;
        string tempLocation;
        string tempTrace;
        void ObserveTemp(string trace)
        {
            if (tempWarnings++ == 0)
            {
                tempDue = Time.realtimeSinceStartup + 3f;
                var loader = NetworkLevelLoader.Instance;
                tempLocation = SceneManagerHelper.ActiveSceneName + (loader && loader.InLoading ?
                    " loading " + loader.TargetScene : " during gameplay or menu");
            }
            if (string.IsNullOrEmpty(tempTrace) && !string.IsNullOrEmpty(trace))
                tempTrace = trace.Substring(0, Math.Min(trace.Length, 1200));
        }
        void ReportTemp()
        {
            int count = tempWarnings;
            tempWarnings = 0;
            if (Log != null)
                Log.LogInfo("Unity temporary job memory warnings=" + count + ", first seen in " +
                    tempLocation + ". " + (tempTrace ?? "No allocation trace supplied by Unity."));
            tempTrace = null;
        }
        void OnEnable() { Application.logMessageReceived += OnMessage; }
        void OnDisable() { Application.logMessageReceived -= OnMessage; pending=false; earlyPending=false; warnings=0; origin=null; tempWarnings=0; tempTrace=null; }
        void OnMessage(string message, string trace, LogType type)
        {
            if (message != null && message.StartsWith("Internal: JobTempAlloc has allocations that are more than", StringComparison.Ordinal))
            {
                ObserveTemp(trace);
                return;
            }
            if (message == null || !message.StartsWith("Failed to create agent because it is not close enough to the NavMesh", StringComparison.Ordinal)) return;
            warnings++;
            if (pending) return;
            pending=true; earlyPending=true; due=Time.realtimeSinceStartup+10f;
            origin=string.IsNullOrEmpty(trace)?"No stack trace supplied by Unity.":trace.Substring(0,Math.Min(trace.Length,2400));
        }
        void Update()
        {
            if (tempWarnings > 0 && Time.realtimeSinceStartup >= tempDue) ReportTemp();
            if (earlyPending)
            {
                earlyPending=false;
                if (Log!=null)
                {
                    Log.LogInfo("Navigation warning origin: "+origin);
                    Report(warnings,true);
                }
                origin=null;
            }
            if (!pending || Time.realtimeSinceStartup < due) return;
            pending=false;
            int count=warnings;warnings=0;
            if (Log == null) return;
            Report(count,false);
        }
        void Report(int count,bool early)
        {
            try
            {
                int remaining=0;
                foreach (var agent in UnityEngine.Object.FindObjectsOfType<NavMeshAgent>())
                {
                    if (!agent || !agent.enabled || !agent.gameObject.activeInHierarchy || agent.isOnNavMesh) continue;
                    remaining++;
                    if (remaining>12) continue;
                    var pos=agent.transform.position;
                    string path=agent.name;
                    for(var parent=agent.transform.parent;parent!=null;parent=parent.parent) path=parent.name+"/"+path;
                    Log.LogWarning((early?"Early navigation candidate: ":"Navigation check: ")+agent.gameObject.scene.name+" / "+path+" at "+pos.x.ToString("F2",CultureInfo.InvariantCulture)+", "+pos.y.ToString("F2",CultureInfo.InvariantCulture)+", "+pos.z.ToString("F2",CultureInfo.InvariantCulture)+(early?" is off the NavMesh on the next update. This may be temporary; its connection to the warning is not established.":" is still off the NavMesh."));
                }
                Log.LogInfo((early?"Early navigation check after ":"Navigation check after ")+count+" placement warnings: "+remaining+" active agents still off the NavMesh. No agents were changed.");
            }
            catch (Exception ex) { Log.LogWarning("Navigation diagnostic could not finish: "+ex); }
        }
    }
}
