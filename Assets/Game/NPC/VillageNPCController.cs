using System;
using NarutoGame.Animation;
using NarutoGame.Dialogue;
using NarutoGame.Enemies;
using NarutoGame.Player;
using NarutoGame.World;
using UnityEngine;

namespace NarutoGame.NPC
{
    public enum VillageNPCRole
    {
        QuestGiver,
        ShopMerchant,
        SkillMentor,
        VillagerCitizen
    }

    /// <summary>
    /// Gate 5 Living Village NPC Controller:
    ///   - Follows Day/Night schedule (strolls village avenue by day, shelters near eaves at night/rain)
    ///   - Reacts dynamically when combat erupts nearby (backs away safely!)
    ///   - Provides E/G interaction hooks for Quest Givers, Shopkeepers, Mentors, & Citizens
    ///   - Dialogue uses structured DialogueRunner IDs with NO subtitle text (TODO_SUBTITLE)
    /// </summary>
    public sealed class VillageNPCController : MonoBehaviour
    {
        public static event Action<VillageNPCController> OnNpcInteracted;

        public string npcId = "Tsunade";
        public string displayNameVi = "Tsunade (Hokage V)";
        public string villageId = "Konoha";
        public VillageNPCRole npcRole = VillageNPCRole.QuestGiver;
        public string dialogueSequenceId = "SEQ_NPC_VILLAGER";
        public float interactRadius = 4.2f;

        public string CurrentBehaviorState { get; private set; } = "DayStroll";

        Vector3 _homePos;
        Vector3 _shelterPos;
        Vector3 _strollTarget;
        float _strollWait;
        ShinobiAnimationRigController _rigController;
        float _lastFrameSpeed;
        float _lastFrameTurnRate;

        void Start()
        {
            _homePos = transform.position;
            _shelterPos = _homePos + new Vector3(4.5f, 0f, -3.5f);
            _strollTarget = _homePos;
            _rigController = GetComponent<ShinobiAnimationRigController>() ?? GetComponentInChildren<ShinobiAnimationRigController>();
        }

        public static bool AnyNpcInInteractRange { get; private set; }
        static int _lastNpcRangeFrame = -1;

        void Update()
        {
            float dt = Time.deltaTime;
            _lastFrameSpeed = 0f;
            _lastFrameTurnRate = 0f;

            // 1. Check nearby active combat -> villagers react by stepping back cautiously
            if (npcRole == VillageNPCRole.VillagerCitizen && IsCombatNearby())
            {
                CurrentBehaviorState = "CombatFlee";
                MoveToward(_shelterPos, 3.6f, dt);
                _rigController?.FeedLocomotionTelemetry(_lastFrameSpeed, 0f, true, _lastFrameTurnRate);
                return;
            }

            // 2. Day/Night & Rain Schedule
            float hour = WeatherAndDayNightManager.Instance != null ? WeatherAndDayNightManager.Instance.timeOfDayHours : 14f;
            bool isNight = hour < 6f || hour >= 20f;
            bool isRain = WeatherAndDayNightManager.Instance != null && WeatherAndDayNightManager.Instance.ActiveWeather == RegionWeatherType.Rain;

            if ((isNight || isRain) && npcRole == VillageNPCRole.VillagerCitizen)
            {
                CurrentBehaviorState = isRain ? "RainShelter" : "NightRest";
                MoveToward(_shelterPos, 2.2f, dt);
            }
            else if (npcRole == VillageNPCRole.VillagerCitizen)
            {
                CurrentBehaviorState = "DayStroll";
                if (Vector3.Distance(transform.position, _strollTarget) < 0.8f)
                {
                    _strollWait -= dt;
                    if (_strollWait <= 0f)
                    {
                        Vector2 rnd = UnityEngine.Random.insideUnitCircle * 7f;
                        _strollTarget = _homePos + new Vector3(rnd.x, 0f, rnd.y);
                        _strollWait = UnityEngine.Random.Range(2.5f, 5.5f);
                    }
                }
                else
                {
                    MoveToward(_strollTarget, 1.85f, dt);
                }
            }
            else
            {
                CurrentBehaviorState = "Stationed";
            }

            // 3. Player Proximity Interaction (Key G)
            if (_lastNpcRangeFrame != Time.frameCount)
            {
                _lastNpcRangeFrame = Time.frameCount;
                AnyNpcInInteractRange = false;
            }
            Transform player = NinjaPlayerController.Instance != null ? NinjaPlayerController.Instance.ActiveActor : null;
            if (player != null && Vector3.Distance(transform.position, player.position) <= interactRadius)
            {
                AnyNpcInInteractRange = true;
                // Face player politely
                Vector3 toP = player.position - transform.position;
                toP.y = 0f;
                if (toP.sqrMagnitude > 0.04f)
                    transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(toP.normalized), dt * 6f);

                if (Input.GetKeyDown(KeyCode.G))
                    TriggerInteraction();
            }

            // Always drive Humanoid Walk/Jog/Idle BlendTree + Foot IK (ZERO sliding villagers!)
            _rigController?.FeedLocomotionTelemetry(_lastFrameSpeed, 0f, true, _lastFrameTurnRate);
        }

        public void TriggerInteraction()
        {
            // Triggers structured non-subtitled dialogue hook (TODO_SUBTITLE) + notifies Quest/Shop/Mentor UI!
            if (!string.IsNullOrEmpty(dialogueSequenceId))
                DialogueRunner.Instance?.PlaySequence(dialogueSequenceId, null, fastMode: false);

            OnNpcInteracted?.Invoke(this);
        }

        void MoveToward(Vector3 dst, float speed, float dt)
        {
            Vector3 to = dst - transform.position;
            to.y = 0f;
            float d = to.magnitude;
            if (d < 0.08f) return;
            Vector3 dir = to / d;
            float step = Mathf.Min(d, speed * dt);
            Vector3 next = transform.position + dir * step;
            if (WorldChunkStreamer.Instance != null)
            {
                float gy = WorldChunkStreamer.Instance.SampleGroundHeight(next, next.y);
                if (Mathf.Abs(gy - next.y) < 8f) next.y = gy + 0.03f;
            }
            float prevYaw = transform.eulerAngles.y;
            transform.position = next;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), Mathf.Clamp01(dt * 8f));
            _lastFrameSpeed = step / Mathf.Max(0.0001f, dt);
            _lastFrameTurnRate = Mathf.DeltaAngle(prevYaw, transform.eulerAngles.y) / Mathf.Max(0.0001f, dt);
        }

        bool IsCombatNearby()
        {
            var enemies = FindObjectsOfType<EnemyAIController>();
            for (int i = 0; i < enemies.Length; i++)
                if (enemies[i].IsAlive && enemies[i].aiState == EnemyAIState.Attack &&
                    Vector3.Distance(transform.position, enemies[i].transform.position) < 18f)
                    return true;
            return false;
        }
    }
}
