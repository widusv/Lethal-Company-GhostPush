// 编译时将 GhostPushEntrance.cs 与 GhostPush.cs、GhostPushUI.cs 一起交给现有 C# 5 编译器。
// 宿主依赖：attached、target、LocalPlayer()、TryCall()、PatchPrefix()、PatchOne()、hPatch、patchOk。
// FixedUpdate() 处理门交互，Harmony 接入 LateUpdate()、PushEnemy()、OnDisable() 和原版传送。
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
        private const float MaskedEntranceSnapRadius = 5f; // TeleportMaskedEnemy 使用的 NavMesh 搜索半径。
        private const float MaskedEntranceLandingTolerance = 0.25f;
        private const BindingFlags MaskedEntranceMethods = BindingFlags.Instance | BindingFlags.NonPublic;

        private static GhostPushBehaviour maskedEntranceHost;
        private static bool maskedEntranceHooksAttempted;
        private static bool maskedEntranceHooksReady;

        private MaskedPlayerEnemy entranceMasked;
        private EntranceTeleport[] cachedMaskedEntrances;
        private float nextMaskedEntranceScan;
        private EntranceTeleport pendingMaskedEntrance;
        private EntranceTeleport readyMaskedEntrance;
        private MaskedPlayerEnemy maskedDoorTeleport;
        private float maskedGateReadyAt;
        private int maskedEntranceSide;
        private PlayerControllerB maskedEntranceFollowBody;
        private Vector3 maskedEntranceBodyStart;

        private void FixedUpdate()
        {
            try
            {
                MaskedPlayerEnemy masked = target as MaskedPlayerEnemy;
                if (attached && masked != null && hPatch != null && !maskedEntranceHooksAttempted)
                    InstallMaskedEntranceHooks();
                if (!maskedEntranceHooksReady)
                    return;
                if (attached && masked != null)
                    maskedEntranceHost = this;
                if (maskedEntranceHost != this)
                    return;

                if (!DrivesMaskedEntrance(masked) || Time.time < tpFreezeUntil)
                {
                    if (pendingMaskedEntrance != null)
                    {
                        Debug.Log("[GhostPush] 伪人门准备取消，ID " + pendingMaskedEntrance.entranceId
                            + "，控制状态已变化");
                    }
                    ResetMaskedEntrance();
                    return;
                }

                TickMaskedEntrance(masked, virtualPos);
            }
            catch (Exception error)
            {
                HandleMaskedEntranceError(error);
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
                __instance.maskedEntranceFollowBody = null;
                if (__instance.pendingMaskedEntrance == null || !__instance.followPlayer
                    || !__instance.DrivesMaskedEntrance(__instance.entranceMasked))
                    return;

                PlayerControllerB body = __instance.LocalPlayer();
                if (body != null && !body.isPlayerDead)
                {
                    __instance.maskedEntranceFollowBody = body;
                    __instance.maskedEntranceBodyStart = body.transform.position;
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

                // 放行计时结束后由模组发起的这一次同步传送。
                if (host.maskedDoorTeleport == __instance)
                {
                    host.maskedDoorTeleport = null;
                    return true;
                }

                // 原版可能在下一次 FixedUpdate 之前到门口。这里只拦截，计时由 FixedUpdate 负责。
                return host.pendingMaskedEntrance == null && host.readyMaskedEntrance == null
                    && host.FindMaskedEntrance(__instance, host.virtualPos) == null;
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

                // 原版传送设好了本地位置。位移控制从这个位置继续，避免写回旧门口。
                Vector3 arrival = __instance.transform.position;
                host.RebaseMaskedEntrancePosition(arrival);

                host.pendingMaskedEntrance = null;
                host.entranceMasked = __instance;
                host.readyMaskedEntrance = host.FindMaskedEntrance(__instance, arrival);
            }
            catch (Exception error) { host.HandleMaskedEntranceError(error); }
        }

        private void RebaseMaskedEntrancePosition(Vector3 position)
        {
            virtualPos = position;
            lastPos = position;
            lastSafePos = position;
            safeSet = true;
            lastPushedValid = false;
            moveVel = Vector3.zero;
            vy = 0f;
            fallT = 0f;
            stuckT = 0f;
            if (shadowGO != null)
                shadowGO.transform.position = position;
        }

        private void TickMaskedEntrance(MaskedPlayerEnemy masked, Vector3 position)
        {
            if (entranceMasked != masked)
            {
                ResetMaskedEntrance();
                entranceMasked = masked;
            }
            float distanceSquared;
            if (readyMaskedEntrance != null && IsNearMaskedEntrance(readyMaskedEntrance, masked, position, out distanceSquared))
                return;
            readyMaskedEntrance = null;

            EntranceTeleport door = FindMaskedEntrance(masked, position);
            if (pendingMaskedEntrance != null)
            {
                if (pendingMaskedEntrance == door)
                {
                    if (Time.time >= maskedGateReadyAt)
                    {
                        pendingMaskedEntrance = null;
                        readyMaskedEntrance = door;
                        TeleportThroughMaskedDoor(masked, door);
                    }
                    return;
                }
                Debug.Log("[GhostPush] 伪人门准备取消，ID " + pendingMaskedEntrance.entranceId
                    + (door == null ? "，已离开门的触发范围" : "，改用更近的门 ID " + door.entranceId));
                pendingMaskedEntrance = null;
            }

            if (door == null)
                return;

            Vector3 normal = MaskedEntranceNormal(door);
            if (normal == Vector3.zero)
                return;
            maskedEntranceSide = Vector3.Dot(position - door.entrancePoint.position, normal) >= 0f ? 1 : -1;
            pendingMaskedEntrance = door;
            maskedGateReadyAt = Time.time + MaskedEntranceDelay;
            Debug.Log("[GhostPush] 伪人门开始准备，ID " + door.entranceId
                + (masked.isOutside ? "，室外到室内" : "，室内到室外"));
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

        // 由 FixedUpdate 的异常处理保护。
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
                Debug.LogWarning("[GhostPush] 伪人门交互没有可用的配对门，ID " + door.entranceId);
                PlayMaskedDoorCreak(door);
                return;
            }

            RoundManager round = RoundManager.Instance;
            if (round == null)
            {
                Debug.LogWarning("[GhostPush] 伪人门传送时场景尚未就绪，ID " + door.entranceId);
                return;
            }
            Vector3 destination = otherSide.entrancePoint.position;
            Vector3 expectedArrival = round.GetNavMeshPosition(destination, new NavMeshHit(),
                MaskedEntranceSnapRadius, NavMesh.AllAreas);
            if (!round.GotNavMeshPositionResult)
            {
                Debug.LogWarning("[GhostPush] 伪人门另一侧没有找到 NavMesh 落点，ID " + door.entranceId
                    + "，门坐标 " + destination);
                PlayMaskedDoorCreak(door);
                return;
            }

            Vector3 departure = masked.transform.position;
            Vector3 fallback = safeSet ? lastSafePos : departure;
            bool wasOutside = masked.isOutside;
            // 通向设施内的门物件位于室外。用落点侧门的标记描述传送后的室内外状态。
            bool outsideAfter = otherSide.isEntranceToBuilding;
            string error = SyncMaskedDoorTeleport(masked, destination, outsideAfter);
            Vector3 arrival = masked.transform.position;
            float landingErrorSquared = (arrival - expectedArrival).sqrMagnitude;
            if (error == null && masked.isOutside == outsideAfter
                && landingErrorSquared <= MaskedEntranceLandingTolerance * MaskedEntranceLandingTolerance)
            {
                // 原版已经写入实时钟冷却。这里直接更新位移基准，避免依赖传送后置钩子的执行。
                RebaseMaskedEntrancePosition(arrival);
                readyMaskedEntrance = otherSide;
                PlayMaskedDoorCreak(otherSide);
                Debug.Log("[GhostPush] 伪人门传送完成，ID " + door.entranceId + "，落点 " + arrival);
                return;
            }

            Debug.LogWarning("[GhostPush] 伪人门传送失败，ID " + door.entranceId + "，"
                + (error ?? "落点或室内外状态异常") + "，isOutside 实际 " + masked.isOutside
                + "，预期 " + outsideAfter + "，落点偏差 " + Mathf.Sqrt(landingErrorSquared).ToString("0.00") + " 米"
                + "，出发 " + departure + "，预期落点 " + expectedArrival + "，实际落点 " + arrival);
            if (!DrivesMaskedEntrance(masked))
            {
                ResetMaskedEntrance();
                return;
            }
            if (arrival != departure || masked.isOutside != wasOutside)
            {
                string rollbackError = SyncMaskedDoorTeleport(masked, fallback, wasOutside);
                if (rollbackError == null && masked.isOutside == wasOutside)
                    RebaseMaskedEntrancePosition(masked.transform.position);
                else
                    Debug.LogWarning("[GhostPush] 伪人门传送回退失败：" + (rollbackError ?? "室内外状态未恢复"));
            }
            readyMaskedEntrance = door;
        }

        private string SyncMaskedDoorTeleport(MaskedPlayerEnemy masked, Vector3 position, bool outside)
        {
            // 原版传送会在本机额外播放落点侧主门的音效，消防门传送也会走这段逻辑。
            EntranceTeleport nativeAudioDoor = RoundManager.FindMainEntranceScript(outside);
            AudioClip[] originalClips = nativeAudioDoor != null ? nativeAudioDoor.doorAudios : null;
            try
            {
                if (nativeAudioDoor != null)
                    nativeAudioDoor.doorAudios = null;
                maskedDoorTeleport = masked;
                return TryCall(masked, "TeleportMaskedEnemyAndSync", position, outside);
            }
            finally
            {
                maskedDoorTeleport = null;
                if (nativeAudioDoor != null)
                    nativeAudioDoor.doorAudios = originalClips;
            }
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

        private static void PlayMaskedDoorCreak(EntranceTeleport door)
        {
            AudioClip[] clips = door.doorAudios;
            AudioSource source = door.entrancePointAudio;
            if (clips == null || clips.Length == 0 || source == null || source.isPlaying)
                return;

            AudioClip clip = clips[UnityEngine.Random.Range(0, clips.Length)];
            if (clip != null)
                source.PlayOneShot(clip);
        }

        private void ResetMaskedEntrance()
        {
            entranceMasked = null;
            readyMaskedEntrance = null;
            pendingMaskedEntrance = null;
            maskedEntranceFollowBody = null;
            cachedMaskedEntrances = null;
        }

        private void HandleMaskedEntranceError(Exception error)
        {
            try { ResetMaskedEntrance(); }
            catch (Exception) { }
            Debug.LogWarning("[GhostPush] 伪人门交互失败：" + error.Message);
        }
    }
}
