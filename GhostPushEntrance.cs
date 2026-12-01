// 编译时将 GhostPushEntrance.cs 与 GhostPush.cs、GhostPushUI.cs 一起交给现有 C# 5 编译器。
// 宿主依赖：attached、target、LocalPlayer()、Get()、Set()、TryCall()、PatchPrefix()、PatchOne()、hPatch、patchOk。
// 通过宿主已加载的 Harmony 接入 LateUpdate()、PushEnemy() 和 OnDisable()。
// 使用 aiChase、freezeWrite、tpFreezeUntil 判断位移控制状态，并复用 virtualPos、lastPos、
// shadowGO、moveVel、vy、grounded、stuckT、fallT、safeSet、lastSafePos、lastPushedValid、
// followPlayer 和 bodyAnchor 同步门前位置及原版传送后的位移基准。
using System;
using System.Reflection;
using GameNetcodeStuff;
using UnityEngine;
using UnityEngine.AI;

namespace GhostPush
{
    public partial class GhostPushBehaviour
    {
        private const float MaskedEntranceScanInterval = 0.25f;
        private const float MaskedEntranceRadius = 3.5f;
        private const float MaskedEntranceHeight = 1.75f;
        private const float MaskedEntranceDelay = 2.5f;
        private const float MaskedEntranceClearance = 0.08f;
        private const float MaskedFireExitSnapRadius = 1.75f;
        private const float MaskedFireExitLandingTolerance = 0.25f;
        private const BindingFlags MaskedEntranceMethods = BindingFlags.Instance | BindingFlags.NonPublic;

        private static GhostPushBehaviour maskedEntranceHost;
        private static bool maskedEntranceHooksAttempted;
        private static bool maskedEntranceHooksReady;

        private MaskedPlayerEnemy entranceMasked;
        private EntranceTeleport[] cachedMaskedEntrances;
        private float nextMaskedEntranceScan;
        private EntranceTeleport pendingMaskedEntrance;
        private EntranceTeleport readyMaskedEntrance;
        private bool maskedEntranceJustArrived;
        private MaskedPlayerEnemy maskedFireTeleport;
        private EntranceTeleport openingMaskedDoor;
        private float openingMaskedDoorLastUse;
        private EntranceTeleport maskedEntranceAudioDoor;
        private float maskedEntranceAudioLastUse;
        private float maskedGateReadyAt;
        private int maskedEntranceSide;
        private PlayerControllerB maskedEntranceFollowBody;
        private Vector3 maskedEntranceBodyStart;

        private void FixedUpdate()
        {
            try
            {
                MaskedPlayerEnemy masked = target as MaskedPlayerEnemy;
                if (!attached || masked == null || hPatch == null)
                    return;

                if (!maskedEntranceHooksAttempted)
                    InstallMaskedEntranceHooks();
                if (maskedEntranceHooksReady)
                    maskedEntranceHost = this;
            }
            catch (Exception error)
            {
                Debug.LogWarning("[GhostPush] 伪人门交互初始化失败：" + error.Message);
            }
        }

        private static void InstallMaskedEntranceHooks()
        {
            maskedEntranceHooksAttempted = true;
            Type host = typeof(GhostPushBehaviour);
            Type masked = typeof(MaskedPlayerEnemy);
            Type[] teleportArgs = { typeof(Vector3), typeof(bool) };
            MethodInfo teleportAndSync = masked.GetMethod("TeleportMaskedEnemyAndSync", MaskedEntranceMethods,
                null, teleportArgs, null);
            MethodInfo teleport = masked.GetMethod("TeleportMaskedEnemy", MaskedEntranceMethods, null, teleportArgs, null);
            if (teleportAndSync == null || teleport == null)
            {
                Debug.LogWarning("[GhostPush] 当前版本的伪人传送接口不匹配");
                return;
            }

            if (PatchPrefix(host.GetMethod("LateUpdate", MaskedEntranceMethods), "Pre_MaskedEntranceFrame")
                && PatchPrefix(host.GetMethod("PushEnemy", MaskedEntranceMethods), "Pre_MaskedEntrancePush")
                && PatchPrefix(host.GetMethod("OnDisable", MaskedEntranceMethods), "Pre_MaskedEntranceDisable")
                && PatchPrefix(teleportAndSync, "Pre_MaskedEntranceTeleport"))
            {
                int previousPatchCount = patchOk;
                PatchOne(teleport, "Post_MaskedEntranceTeleport");
                maskedEntranceHooksReady = patchOk > previousPatchCount;
            }
            if (!maskedEntranceHooksReady)
                Debug.LogWarning("[GhostPush] 伪人门交互钩子安装失败");
        }

        private bool DrivesMaskedEntrance(MaskedPlayerEnemy masked)
        {
            return isActiveAndEnabled && attached && masked != null && target == masked
                && masked.IsOwner && !masked.isEnemyDead && !aiChase && !freezeWrite;
        }

        private static void Pre_MaskedEntranceFrame(GhostPushBehaviour __instance)
        {
            if (__instance != maskedEntranceHost)
                return;
            try
            {
                MaskedPlayerEnemy masked = __instance.target as MaskedPlayerEnemy;
                __instance.maskedEntranceFollowBody = null;
                if (!__instance.DrivesMaskedEntrance(masked) || Time.time < __instance.tpFreezeUntil)
                {
                    __instance.ResetMaskedEntrance();
                    return;
                }

                __instance.TickMaskedEntrance(masked, masked.transform.position, false);
                if (__instance.pendingMaskedEntrance != null && __instance.followPlayer)
                {
                    PlayerControllerB body = __instance.LocalPlayer();
                    if (body != null && !body.isPlayerDead)
                    {
                        __instance.maskedEntranceFollowBody = body;
                        __instance.maskedEntranceBodyStart = body.transform.position;
                    }
                }
            }
            catch (Exception error) { __instance.HandleMaskedEntranceError(error); }
        }

        private static void Pre_MaskedEntrancePush(GhostPushBehaviour __instance, ref Vector3 pos)
        {
            if (__instance != maskedEntranceHost || __instance.pendingMaskedEntrance == null)
                return;
            try
            {
                if (__instance.DrivesMaskedEntrance(__instance.entranceMasked))
                    __instance.ClampMaskedEntrancePosition(ref pos);
                else
                    __instance.ResetMaskedEntrance();
            }
            catch (Exception error) { __instance.HandleMaskedEntranceError(error); }
        }

        private static void Pre_MaskedEntranceDisable(GhostPushBehaviour __instance)
        {
            if (__instance != maskedEntranceHost)
                return;
            maskedEntranceHost = null;
            try { __instance.ResetMaskedEntrance(); }
            catch (Exception error) { __instance.HandleMaskedEntranceError(error); }
        }

        private static bool Pre_MaskedEntranceTeleport(MaskedPlayerEnemy __instance)
        {
            GhostPushBehaviour host = maskedEntranceHost;
            if (host == null)
                return true;
            try
            {
                if (!host.DrivesMaskedEntrance(__instance))
                    return true;

                // 仅放行本次由消防门发起的同步传送。
                if (host.maskedFireTeleport == __instance)
                {
                    host.maskedFireTeleport = null;
                    return true;
                }

                // 原版仍自行决定何时走主门，等待期间只拦本地正在控制的这一只。
                host.TickMaskedEntrance(__instance, __instance.transform.position, true);
                return host.pendingMaskedEntrance == null
                    && (host.readyMaskedEntrance == null || host.readyMaskedEntrance.entranceId == 0);
            }
            catch (Exception error)
            {
                host.HandleMaskedEntranceError(error);
                return true;
            }
        }

        private static void Post_MaskedEntranceTeleport(MaskedPlayerEnemy __instance)
        {
            GhostPushBehaviour host = maskedEntranceHost;
            if (host == null)
                return;
            try
            {
                if (!host.DrivesMaskedEntrance(__instance))
                    return;

                // 原生传送已经定位并同步。位移控制下一帧从落点继续，避免写回旧门口。
                Vector3 arrival = __instance.transform.position;
                host.virtualPos = arrival;
                host.lastPos = arrival;
                host.lastSafePos = arrival;
                host.safeSet = true;
                host.lastPushedValid = false;
                host.moveVel = Vector3.zero;
                host.vy = 0f;
                host.fallT = 0f;
                host.stuckT = 0f;
                if (host.shadowGO != null)
                    host.shadowGO.transform.position = arrival;

                host.CloseMaskedEntrance(false);
                host.entranceMasked = __instance;
                host.readyMaskedEntrance = host.FindMaskedEntrance(__instance, arrival);
                host.maskedEntranceJustArrived = host.readyMaskedEntrance != null;
            }
            catch (Exception error) { host.HandleMaskedEntranceError(error); }
        }

        private void TickMaskedEntrance(MaskedPlayerEnemy masked, Vector3 position, bool originalTeleportRequested)
        {
            if (entranceMasked != masked)
            {
                ResetMaskedEntrance();
                entranceMasked = masked;
            }
            EntranceTeleport door = FindMaskedEntrance(masked, position);
            if (pendingMaskedEntrance != null)
            {
                if (pendingMaskedEntrance != door)
                    CloseMaskedEntrance(false);
                else
                {
                    // 消防门从 LateUpdate 发起，避免在原版主门传送的前置钩子里嵌套传送。
                    if (Time.time >= maskedGateReadyAt && (door.entranceId == 0 || !originalTeleportRequested))
                    {
                        readyMaskedEntrance = door;
                        CloseMaskedEntrance(true);
                        if (door.entranceId != 0)
                            TeleportThroughMaskedDoor(masked, door);
                    }
                    return;
                }
            }

            if (readyMaskedEntrance != null)
            {
                float distanceSquared;
                if (readyMaskedEntrance.entranceId == 0
                    ? IsNearMaskedEntrance(readyMaskedEntrance, masked, position, out distanceSquared)
                        && (!maskedEntranceJustArrived || !originalTeleportRequested)
                    : readyMaskedEntrance == door)
                    return;
                readyMaskedEntrance = null;
                maskedEntranceJustArrived = false;
            }

            if (door == null)
                return;

            Vector3 normal = MaskedEntranceNormal(door);
            if (normal == Vector3.zero)
                return;
            maskedEntranceSide = Vector3.Dot(position - door.entrancePoint.position, normal) >= 0f ? 1 : -1;
            pendingMaskedEntrance = door;
            maskedGateReadyAt = Time.time + MaskedEntranceDelay;
            OpenMaskedEntrance(door);
        }

        private EntranceTeleport FindMaskedEntrance(MaskedPlayerEnemy masked, Vector3 position)
        {
            if (cachedMaskedEntrances == null || Time.time >= nextMaskedEntranceScan)
            {
                cachedMaskedEntrances = UnityEngine.Object.FindObjectsOfType<EntranceTeleport>();
                nextMaskedEntranceScan = Time.time + MaskedEntranceScanInterval;
            }

            EntranceTeleport nearest = null;
            float closestDistanceSquared = float.PositiveInfinity;
            foreach (EntranceTeleport door in cachedMaskedEntrances)
            {
                float distanceSquared;
                if (IsNearMaskedEntrance(door, masked, position, out distanceSquared) && distanceSquared < closestDistanceSquared)
                {
                    nearest = door;
                    closestDistanceSquared = distanceSquared;
                }
            }
            return nearest;
        }

        private static bool IsNearMaskedEntrance(EntranceTeleport door, MaskedPlayerEnemy masked, Vector3 position,
            out float distanceSquared)
        {
            distanceSquared = float.PositiveInfinity;
            // isOutside == true 表示伪人在设施外（EnemyAI.GetAINodes 用它选 outsideAINodes / allAINodes）
            // 在外面要找"进入建筑"的门（isEntranceToBuilding == true），在里面要找"出建筑"的门（false）
            // 两个标记相等时方向匹配。下面的提前返回排除方向不同的门。
            if (door == null || !door.isActiveAndEnabled || door.entrancePoint == null
                || door.entranceId < 0 || door.isEntranceToBuilding != masked.isOutside)
                return false;

            Vector3 delta = position - door.entrancePoint.position;
            if (Mathf.Abs(delta.y) > MaskedEntranceHeight)
                return false;
            distanceSquared = delta.x * delta.x + delta.z * delta.z;
            return distanceSquared <= MaskedEntranceRadius * MaskedEntranceRadius;
        }

        // 由 Pre_MaskedEntranceFrame 的异常处理保护。
        private void TeleportThroughMaskedDoor(MaskedPlayerEnemy masked, EntranceTeleport door)
        {
            if (!DrivesMaskedEntrance(masked))
            {
                ResetMaskedEntrance();
                return;
            }

            if (door.exitScript == null)
                door.FindExitPoint();
            EntranceTeleport otherSide = door.exitScript;
            if (otherSide == null || !otherSide.isActiveAndEnabled || otherSide.entrancePoint == null
                || otherSide.entranceId != door.entranceId || otherSide.isEntranceToBuilding == door.isEntranceToBuilding)
            {
                Debug.LogWarning("[GhostPush] 消防门没有可用的配对门，ID " + door.entranceId);
                return;
            }

            NavMeshHit destination;
            if (RoundManager.Instance == null || !NavMesh.SamplePosition(otherSide.entrancePoint.position,
                out destination, MaskedFireExitSnapRadius, NavMesh.AllAreas))
            {
                Debug.LogWarning("[GhostPush] 消防门另一侧没有可用的 NavMesh 落点，ID " + door.entranceId);
                return;
            }

            Vector3 departure = masked.transform.position;
            Vector3 fallback = safeSet ? lastSafePos : departure;
            bool wasOutside = masked.isOutside;
            // 通向设施内的门物件位于室外。用落点侧门的标记描述传送后的室内外状态。
            bool outsideAfter = otherSide.isEntranceToBuilding;
            string error = SyncMaskedFireTeleport(masked, destination.position, outsideAfter);
            Vector3 arrival = masked.transform.position;
            if (error == null && masked.isOutside == outsideAfter
                && (arrival - destination.position).sqrMagnitude <= MaskedFireExitLandingTolerance * MaskedFireExitLandingTolerance)
            {
                // 原版冷却用实时钟。留在落点侧门口时也不要自动折返。
                Set(masked, "timeAtLastUsingEntrance", Time.realtimeSinceStartup);
                readyMaskedEntrance = otherSide;
                return;
            }

            Debug.LogWarning("[GhostPush] 伪人消防门传送失败，ID " + door.entranceId + "，"
                + (error ?? "落点或室内外状态异常"));
            if (!DrivesMaskedEntrance(masked))
            {
                ResetMaskedEntrance();
                return;
            }
            if (arrival != departure || masked.isOutside != wasOutside)
            {
                string rollbackError = SyncMaskedFireTeleport(masked, fallback, wasOutside);
                if (rollbackError != null)
                    Debug.LogWarning("[GhostPush] 伪人消防门回退失败：" + rollbackError);
            }
            readyMaskedEntrance = door;
            maskedEntranceJustArrived = false;
        }

        private string SyncMaskedFireTeleport(MaskedPlayerEnemy masked, Vector3 position, bool outside)
        {
            maskedFireTeleport = masked;
            try { return TryCall(masked, "TeleportMaskedEnemyAndSync", position, outside); }
            finally { maskedFireTeleport = null; }
        }

        private static Vector3 MaskedEntranceNormal(EntranceTeleport door)
        {
            Vector3 normal = door.entrancePoint.forward;
            normal.y = 0f;
            return normal.normalized;
        }

        private void ClampMaskedEntrancePosition(ref Vector3 position)
        {
            EntranceTeleport door = pendingMaskedEntrance;
            if (door.entrancePoint == null || Time.time >= maskedGateReadyAt)
                return;

            Vector3 normal = MaskedEntranceNormal(door) * maskedEntranceSide;
            if (normal == Vector3.zero)
                return;
            float signedDistance = Vector3.Dot(position - door.entrancePoint.position, normal);
            if (signedDistance >= MaskedEntranceClearance)
                return;

            Vector3 correction = normal * (MaskedEntranceClearance - signedDistance);
            PlayerControllerB body = maskedEntranceFollowBody;
            if (body != null && followPlayer)
            {
                Vector3 intended = position - lastPos;
                intended.y = 0f;
                Vector3 actual = body.transform.position - maskedEntranceBodyStart;
                if (intended.sqrMagnitude > 0.000001f && (actual - intended).sqrMagnitude < 0.000001f)
                {
                    body.transform.position += correction;
                    bodyAnchor = body.transform.position;
                }
            }

            position += correction;
            virtualPos = position;
            if (shadowGO != null)
                shadowGO.transform.position = position;
            if (grounded)
                lastSafePos = position;
            float normalVelocity = Vector3.Dot(moveVel, normal);
            if (normalVelocity < 0f)
                moveVel -= normal * normalVelocity;
            stuckT = 0f;
        }

        private void OpenMaskedEntrance(EntranceTeleport door)
        {
            if (door.entranceId == 0)
            {
                if (TryOpenMaskedDoor(door))
                    return;

                // 主门外侧可能没有 Animator。由成对的内侧门走原版动画入口。
                if (door.exitScript == null)
                    door.FindExitPoint();
                EntranceTeleport otherSide = door.exitScript;
                if (otherSide != null && otherSide.entranceId == door.entranceId
                    && otherSide.isEntranceToBuilding != door.isEntranceToBuilding)
                    TryOpenMaskedDoor(otherSide);
            }

            // 原版 StartOpeningEntrance 只支持主门，消防门复用本地预备音效。

            // 原版没有可用的开门动画时，至少在伪人所在的门口播放一声预备音效。
            StartOfRound round = StartOfRound.Instance;
            if (round == null || door.entrancePointAudio == null || door.entrancePointAudio.isPlaying)
                return;
            RoundManager manager = RoundManager.Instance;
            AudioClip[] clips = !door.isEntranceToBuilding && manager != null && manager.currentDungeonType == 1
                ? round.creakOpenDoorWooden : round.creakOpenDoorMetal;
            if (clips != null && clips.Length > 0 && clips[0] != null)
            {
                maskedEntranceAudioDoor = door;
                maskedEntranceAudioLastUse = door.timeAtLastUse;
                door.entrancePointAudio.PlayOneShot(clips[0]);
            }
        }

        private bool TryOpenMaskedDoor(EntranceTeleport door)
        {
            if (true.Equals(Get(door, "playingCreakAudio")))
                return true;

            openingMaskedDoor = door;
            openingMaskedDoorLastUse = door.timeAtLastUse;
            door.StartOpeningEntrance();
            if (true.Equals(Get(door, "playingCreakAudio")))
                return true;

            openingMaskedDoor = null;
            return false;
        }

        private void CloseMaskedEntrance(bool completed)
        {
            EntranceTeleport audioDoor = maskedEntranceAudioDoor;
            EntranceTeleport door = openingMaskedDoor;
            maskedEntranceAudioDoor = null;
            openingMaskedDoor = null;
            pendingMaskedEntrance = null;

            if (!completed && audioDoor != null && audioDoor.timeAtLastUse == maskedEntranceAudioLastUse
                && audioDoor.entrancePointAudio != null && !true.Equals(Get(audioDoor, "playingCreakAudio")))
                audioDoor.entrancePointAudio.Stop();

            if (door == null || door.timeAtLastUse != openingMaskedDoorLastUse
                || !true.Equals(Get(door, "playingCreakAudio")))
                return;

            door.FinishOpeningEntrance(completed);
            // Finish(false) 只结束本机动画。补一次原版同步，收回其他客户端的准备动画。
            if (!completed && door.IsSpawned)
                door.SyncFinishOpeningEntranceRpc();
        }

        private void ResetMaskedEntrance()
        {
            entranceMasked = null;
            readyMaskedEntrance = null;
            maskedEntranceJustArrived = false;
            maskedEntranceFollowBody = null;
            cachedMaskedEntrances = null;
            CloseMaskedEntrance(false);
        }

        private void HandleMaskedEntranceError(Exception error)
        {
            try { ResetMaskedEntrance(); }
            catch (Exception) { }
            Debug.LogWarning("[GhostPush] 伪人门交互失败：" + error.Message);
        }
    }
}
