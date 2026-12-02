using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ArcaneTowers
{
    public enum AIDifficulty
    {
        Easy = 0,
        Normal = 1,
        Hard = 2
    }

    public enum ArenaTheme
    {
        RoyalArena = 0,
        FrozenCitadel = 1
    }

    /// <summary>
    /// Central match coordinator: manages Start Menu launch, AI difficulty, Arena theme, 3-minute match + 2-minute Sudden Death Overtime
    /// (1x -> 2x -> 3x energy), symmetric territory expansion, battle statistics, card deployment, and Restart.
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }
        private const string PrefDifficulty = "ArcaneTowers_Difficulty";
        private const string PrefArenaTheme = "ArcaneTowers_ArenaTheme";

        [Header("Match Rules")]
        [SerializeField] private float matchDurationSeconds = 180f;      // 3:00 regulation (last 1:00 is 2x energy)
        [SerializeField] private float overtimeDurationSeconds = 120f;   // +2:00 Sudden Death Overtime (first 1:00 is 2x, last 1:00 is 3x)
        [SerializeField] private float finalMinuteThresholdSeconds = 60f;

        [Header("Arena Bounds")]
        [SerializeField] private float arenaHalfWidth = 4.1f;
        [SerializeField] private float playerMinY = -5.85f;
        [SerializeField] private float playerMaxY = -0.55f;
        [SerializeField] private float enemyMinY = 0.55f;
        [SerializeField] private float enemyMaxY = 5.85f;
        [SerializeField] private float pocketMinAbsX = 1.05f;
        [SerializeField] private float pocketMaxExtendY = 3.05f;

        [Header("Lane Waypoints")]
        [SerializeField] private Transform[] playerLeftWaypoints;
        [SerializeField] private Transform[] playerRightWaypoints;
        [SerializeField] private Transform[] enemyLeftWaypoints;
        [SerializeField] private Transform[] enemyRightWaypoints;

        [Header("Systems")]
        [SerializeField] private EnergySystem playerEnergy;
        [SerializeField] private EnergySystem aiEnergy;
        [SerializeField] private CardSystem playerDeck;
        [SerializeField] private CardSystem aiDeck;
        [SerializeField] private AIController aiController;

        [Header("Structures")]
        [SerializeField] private Tower playerFortress;
        [SerializeField] private Tower playerLeftTower;
        [SerializeField] private Tower playerRightTower;
        [SerializeField] private Tower enemyFortress;
        [SerializeField] private Tower enemyLeftTower;
        [SerializeField] private Tower enemyRightTower;

        public float RemainingTime { get; private set; }
        public float MatchElapsedSeconds { get; private set; }
        public bool HasMatchStarted { get; private set; }
        public bool IsOvertime { get; private set; }
        public int EnergyMultiplier { get; private set; } = 1;
        public bool IsDoubleEnergyPhase => EnergyMultiplier >= 2;
        public bool IsTripleEnergyPhase => EnergyMultiplier >= 3;
        public bool IsMatchEnded { get; private set; }
        public AIDifficulty CurrentDifficulty { get; private set; } = AIDifficulty.Normal;
        public ArenaTheme CurrentArenaTheme { get; private set; } = ArenaTheme.RoyalArena;
        public MatchResult Result { get; private set; } = MatchResult.None;
        public string ResultReason { get; private set; } = string.Empty;

        // Post-match battle statistics
        public int PlayerUnitsDeployed { get; private set; }
        public int PlayerSpellsCast { get; private set; }
        public float PlayerDamageDealt { get; private set; }

        public EnergySystem PlayerEnergy => playerEnergy;
        public CardSystem PlayerDeck => playerDeck;
        public Tower PlayerFortress => playerFortress;
        public Tower EnemyFortress => enemyFortress;
        public Tower PlayerLeftTower => playerLeftTower;
        public Tower PlayerRightTower => playerRightTower;
        public Tower EnemyLeftTower => enemyLeftTower;
        public Tower EnemyRightTower => enemyRightTower;

        public event Action OnMatchStarted;
        public event Action<MatchResult, string> OnMatchEnded;
        public event Action OnDoubleEnergyStarted;
        public event Action<int> OnEnergyMultiplierChanged;
        public event Action OnOvertimeStarted;
        public event Action OnCrownsChanged;
        public event Action<Team, Lane> OnTerritoryUnlocked;
        public event Action<Team> OnFortressActivated;

        private bool isMatchActive;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            Time.timeScale = 1f;
            isMatchActive = false;
            HasMatchStarted = false;
            CurrentDifficulty = (AIDifficulty)Mathf.Clamp(PlayerPrefs.GetInt(PrefDifficulty, (int)AIDifficulty.Normal), 0, 2);
            CurrentArenaTheme = (ArenaTheme)Mathf.Clamp(PlayerPrefs.GetInt(PrefArenaTheme, (int)ArenaTheme.RoyalArena), 0, 1);
        }

        private void OnDestroy()
        {
            isMatchActive = false;
        }

        private void Start()
        {
            RemainingTime = Mathf.Max(30f, matchDurationSeconds);
            MatchElapsedSeconds = 0f;
            IsOvertime = false;
            EnergyMultiplier = 1;
            IsMatchEnded = false;
            HasMatchStarted = false;
            isMatchActive = false;
            Result = MatchResult.None;
            PlayerUnitsDeployed = 0;
            PlayerSpellsCast = 0;
            PlayerDamageDealt = 0f;

            playerEnergy?.Initialize();
            aiEnergy?.Initialize();
            playerEnergy?.SetRunning(false);
            aiEnergy?.SetRunning(false);
            playerDeck?.Initialize();
            aiDeck?.Initialize();
            aiController?.Initialize(this, aiEnergy, aiDeck);
            aiController?.SetDifficulty(CurrentDifficulty);
        }

        public void SetDifficulty(AIDifficulty difficulty)
        {
            CurrentDifficulty = difficulty;
            PlayerPrefs.SetInt(PrefDifficulty, (int)difficulty);
            aiController?.SetDifficulty(difficulty);
        }

        public void SetArenaTheme(ArenaTheme theme)
        {
            CurrentArenaTheme = theme;
            PlayerPrefs.SetInt(PrefArenaTheme, (int)theme);
            ArenaAmbient ambient = FindFirstObjectByType<ArenaAmbient>();
            ambient?.ApplyArenaTheme(theme);
        }

        public void BeginMatch(AIDifficulty difficulty)
        {
            if (HasMatchStarted || IsMatchEnded)
                return;

            SetDifficulty(difficulty);
            HasMatchStarted = true;
            isMatchActive = true;
            playerEnergy?.SetRunning(true);
            aiEnergy?.SetRunning(true);
            AudioManager.Instance?.PlayHorn();
            OnMatchStarted?.Invoke();
        }

        public void RecordDamageToTeam(Team damagedTeam, float amount)
        {
            if (!isMatchActive || IsMatchEnded || amount <= 0f)
                return;
            if (damagedTeam == Team.Enemy)
                PlayerDamageDealt += amount;
        }

        private void Update()
        {
            if (!HasMatchStarted || !isMatchActive || IsMatchEnded)
                return;

            float dt = Mathf.Min(Time.deltaTime, 0.1f);
            MatchElapsedSeconds += dt;
            RemainingTime = Mathf.Max(0f, RemainingTime - dt);

            // Regulation final minute (01:00 -> 00:00): switch to 2x energy!
            if (!IsOvertime && EnergyMultiplier < 2 && RemainingTime <= finalMinuteThresholdSeconds)
            {
                SetEnergyMultiplier(2);
            }
            // Overtime final minute (01:00 -> 00:00 of the +2:00 Overtime): switch to 3x energy!
            else if (IsOvertime && EnergyMultiplier < 3 && RemainingTime <= finalMinuteThresholdSeconds)
            {
                SetEnergyMultiplier(3);
            }

            if (RemainingTime <= 0f)
            {
                if (!IsOvertime)
                {
                    // End regulation immediately if one side leads in destroyed towers; otherwise add +2:00 Sudden Death Overtime!
                    int playerDestroyedEnemy = CountDestroyedStructures(Team.Enemy);
                    int enemyDestroyedPlayer = CountDestroyedStructures(Team.Player);
                    if (playerDestroyedEnemy > enemyDestroyedPlayer)
                    {
                        EndMatch(MatchResult.Victory, $"Time's up! Towers destroyed: {playerDestroyedEnemy} vs {enemyDestroyedPlayer}");
                    }
                    else if (enemyDestroyedPlayer > playerDestroyedEnemy)
                    {
                        EndMatch(MatchResult.Defeat, $"Time's up! Towers destroyed: {playerDestroyedEnemy} vs {enemyDestroyedPlayer}");
                    }
                    else
                    {
                        StartOvertime();
                    }
                }
                else
                {
                    ResolveByTimeout();
                }
            }
        }

        private void SetEnergyMultiplier(int multiplier)
        {
            int clamped = Mathf.Clamp(multiplier, 1, 3);
            if (EnergyMultiplier == clamped)
                return;

            EnergyMultiplier = clamped;
            playerEnergy?.SetEnergyMultiplier(clamped);
            aiEnergy?.SetEnergyMultiplier(clamped);

            if (clamped >= 2)
            {
                AudioManager.Instance?.SwitchToIntenseMusic();
                AudioManager.Instance?.PlayDoubleEnergy();
                if (clamped == 2)
                    OnDoubleEnergyStarted?.Invoke();
            }

            OnEnergyMultiplierChanged?.Invoke(clamped);
        }

        private void StartOvertime()
        {
            IsOvertime = true;
            RemainingTime = overtimeDurationSeconds; // +2:00 Sudden Death Overtime (first 1:00 stays 2x, last 1:00 becomes 3x)
            if (EnergyMultiplier < 2)
                SetEnergyMultiplier(2);
            else
                AudioManager.Instance?.PlayHorn();

            OnOvertimeStarted?.Invoke();
        }

        public bool IsLanePocketUnlocked(Team attackerTeam, Lane lane)
        {
            Tower defenderTower = attackerTeam == Team.Player
                ? (lane == Lane.Left ? enemyLeftTower : enemyRightTower)
                : (lane == Lane.Left ? playerLeftTower : playerRightTower);

            return defenderTower != null && defenderTower.Health != null && !defenderTower.Health.IsAlive;
        }

        public bool IsValidUnitSpawnPosition(Team team, Vector3 worldPos)
        {
            if (worldPos.x < -arenaHalfWidth || worldPos.x > arenaHalfWidth)
                return false;

            if (team == Team.Player)
            {
                if (worldPos.y >= playerMinY && worldPos.y <= playerMaxY)
                    return true;
            }
            else
            {
                if (worldPos.y >= enemyMinY && worldPos.y <= enemyMaxY)
                    return true;
            }

            Lane lane = worldPos.x < 0f ? Lane.Left : Lane.Right;
            if (!IsLanePocketUnlocked(team, lane))
                return false;

            bool onLaneBridge = (lane == Lane.Left ? worldPos.x >= -2.95f && worldPos.x <= -1.75f : worldPos.x >= 1.75f && worldPos.x <= 2.95f) &&
                                worldPos.y >= -0.55f && worldPos.y <= 0.55f;
            if (onLaneBridge)
                return true;

            if (Mathf.Abs(worldPos.x) < pocketMinAbsX)
                return false;

            return team == Team.Player
                ? (worldPos.y >= enemyMinY && worldPos.y <= pocketMaxExtendY)
                : (worldPos.y <= playerMaxY && worldPos.y >= -pocketMaxExtendY);
        }

        public bool IsValidPlayerUnitPosition(Vector3 worldPos)
        {
            return IsValidUnitSpawnPosition(Team.Player, worldPos);
        }

        public Vector3 GetPocketCenter(Team attackerTeam, Lane lane)
        {
            float cx = lane == Lane.Left ? -2.35f : 2.35f;
            float cy = attackerTeam == Team.Player ? 1.80f : -1.80f;
            return new Vector3(cx, cy, 0f);
        }

        public bool IsInsideArena(Vector3 worldPos)
        {
            return worldPos.x >= -arenaHalfWidth - 0.15f && worldPos.x <= arenaHalfWidth + 0.15f &&
                   worldPos.y >= playerMinY - 0.15f && worldPos.y <= enemyMaxY + 0.15f;
        }

        public bool TryPlayCardForPlayer(int slotIndex, Vector3 worldPos, out string errorMsg)
        {
            errorMsg = string.Empty;
            if (!HasMatchStarted || IsMatchEnded || playerDeck == null || playerEnergy == null)
                return false;

            CardData card = playerDeck.GetHandCard(slotIndex);
            if (card == null)
                return false;

            if (!playerEnergy.CanAfford(card.energyCost))
            {
                errorMsg = "Not enough energy!";
                return false;
            }

            if (card.cardKind == CardKind.Unit)
            {
                if (!IsValidUnitSpawnPosition(Team.Player, worldPos))
                {
                    errorMsg = "Deploy inside your controlled territory!";
                    return false;
                }
            }
            else if (!IsInsideArena(worldPos))
            {
                errorMsg = "Cast spell inside the arena!";
                return false;
            }

            return ExecuteCardPlay(Team.Player, playerDeck, playerEnergy, slotIndex, worldPos);
        }

        public bool TryPlayCardForAI(int slotIndex, Vector3 worldPos)
        {
            if (!HasMatchStarted || IsMatchEnded || aiDeck == null || aiEnergy == null)
                return false;

            CardData card = aiDeck.GetHandCard(slotIndex);
            if (card == null || !aiEnergy.CanAfford(card.energyCost))
                return false;

            if (card.cardKind == CardKind.Unit)
            {
                if (!IsValidUnitSpawnPosition(Team.Enemy, worldPos))
                    return false;
            }
            else if (!IsInsideArena(worldPos))
            {
                return false;
            }

            return ExecuteCardPlay(Team.Enemy, aiDeck, aiEnergy, slotIndex, worldPos);
        }

        private bool ExecuteCardPlay(Team team, CardSystem deck, EnergySystem energy, int slotIndex, Vector3 worldPos)
        {
            CardData card = deck.GetHandCard(slotIndex);
            if (card == null || !energy.TrySpend(card.energyCost))
                return false;

            deck.PlayCardFromSlot(slotIndex);
            worldPos.z = 0f;

            if (card.cardKind == CardKind.Unit)
            {
                SpawnUnit(card, team, worldPos);
                if (team == Team.Player)
                    PlayerUnitsDeployed += Mathf.Max(1, card.spawnCount);
                AudioManager.Instance?.PlayUnitDeploy(card.unitData);
            }
            else
            {
                SpellEffect.CastSpell(card, team, worldPos);
                if (team == Team.Player)
                    PlayerSpellsCast++;
                AudioManager.Instance?.PlayCardDeploy();
            }

            return true;
        }

        private void SpawnUnit(CardData card, Team team, Vector3 spawnPos)
        {
            if (card.unitData == null)
                return;

            GameObject prefabToSpawn = card.unitPrefab;
            if (prefabToSpawn == null)
            {
                CardSystem fallbackDeck = team == Team.Player ? playerDeck : aiDeck;
                if (fallbackDeck != null)
                {
                    for (int h = 0; h < CardSystem.HandSize && prefabToSpawn == null; h++)
                    {
                        CardData other = fallbackDeck.GetHandCard(h);
                        if (other != null && other.unitPrefab != null)
                            prefabToSpawn = other.unitPrefab;
                    }
                    if (prefabToSpawn == null && fallbackDeck.NextCard != null && fallbackDeck.NextCard.unitPrefab != null)
                        prefabToSpawn = fallbackDeck.NextCard.unitPrefab;
                }
            }
            if (prefabToSpawn == null)
                return;

            Lane lane = spawnPos.x < 0f ? Lane.Left : Lane.Right;
            Transform[] waypoints = GetWaypoints(team, lane);

            // Avoid spawning directly on top of a tower center
            spawnPos = PushAwayFromTowers(spawnPos);

            int count = Mathf.Max(1, card.spawnCount);
            float forwardSign = team == Team.Player ? 1f : -1f;

            for (int i = 0; i < count; i++)
            {
                Vector3 offset = GetFormationOffset(i, count, forwardSign);
                Vector3 unitPos = spawnPos + offset;
                unitPos.x = Mathf.Clamp(unitPos.x, -arenaHalfWidth, arenaHalfWidth);
                GameObject go = Instantiate(prefabToSpawn, unitPos, Quaternion.identity);
                Unit unit = go.GetComponent<Unit>();
                if (unit != null)
                    unit.Initialize(team, lane, card.unitData, waypoints);
            }

            VFXManager.Instance?.SpawnSpawnBurst(spawnPos, team);
        }

        private static Vector3 GetFormationOffset(int index, int count, float forwardSign)
        {
            if (count <= 1)
                return Vector3.zero;
            if (count == 2)
                return new Vector3(index == 0 ? -0.28f : 0.28f, 0f, 0f);
            if (count == 3)
            {
                return index switch
                {
                    0 => new Vector3(0f, 0.26f * forwardSign, 0f),
                    1 => new Vector3(-0.34f, -0.18f * forwardSign, 0f),
                    _ => new Vector3(0.34f, -0.18f * forwardSign, 0f)
                };
            }

            float spacing = 0.52f;
            float startX = -spacing * (count - 1) * 0.5f;
            return new Vector3(startX + index * spacing, 0f, 0f);
        }

        private Vector3 PushAwayFromTowers(Vector3 pos)
        {
            Tower[] towers = { playerFortress, playerLeftTower, playerRightTower, enemyFortress, enemyLeftTower, enemyRightTower };
            for (int i = 0; i < towers.Length; i++)
            {
                Tower t = towers[i];
                if (t == null || t.Health == null || !t.Health.IsAlive) continue;
                Vector3 diff = pos - t.transform.position;
                diff.z = 0f;
                float minDist = t.Health.HitRadius + 0.38f;
                if (diff.magnitude < minDist)
                {
                    Vector3 pushDir = diff.sqrMagnitude > 0.001f ? diff.normalized : Vector3.up;
                    pos = t.transform.position + pushDir * minDist;
                }
            }
            pos.x = Mathf.Clamp(pos.x, -arenaHalfWidth, arenaHalfWidth);
            return pos;
        }

        private Transform[] GetWaypoints(Team team, Lane lane)
        {
            if (team == Team.Player)
                return lane == Lane.Left ? playerLeftWaypoints : playerRightWaypoints;
            return lane == Lane.Left ? enemyLeftWaypoints : enemyRightWaypoints;
        }

        public void NotifyStructureDestroyed(Tower structure)
        {
            if (!isMatchActive || IsMatchEnded || structure == null || structure.Health == null || structure.Health.CurrentHp > 0.01f)
                return;

            OnCrownsChanged?.Invoke();

            if (structure.IsMainFortress)
            {
                CameraShake.Instance?.PlayDramaticFinish(structure.transform.position);
                if (structure.Team == Team.Enemy)
                    EndMatch(MatchResult.Victory, "Enemy King Fortress destroyed!");
                else
                    EndMatch(MatchResult.Defeat, "Your King Fortress was destroyed.");
            }
            else
            {
                // Clash Royale Sudden Death rule: destroying any tower in Overtime wins immediately!
                if (IsOvertime)
                {
                    if (structure.Team == Team.Enemy)
                        EndMatch(MatchResult.Victory, "Sudden Death! Enemy tower destroyed!");
                    else
                        EndMatch(MatchResult.Defeat, "Sudden Death! Your tower was destroyed.");
                    return;
                }

                // Clash Royale rule: losing either Defense Tower wakes up that team's Main Fortress!
                Tower defendingFortress = structure.Team == Team.Player ? playerFortress : enemyFortress;
                defendingFortress?.ActivateFortress();

                Team attacker = structure.Team == Team.Enemy ? Team.Player : Team.Enemy;
                VFXManager.Instance?.SpawnTerritoryUnlockBurst(GetPocketCenter(attacker, structure.Lane), attacker);
                OnTerritoryUnlocked?.Invoke(attacker, structure.Lane);
            }
        }

        public void NotifyFortressActivated(Tower fortress)
        {
            if (fortress != null)
                OnFortressActivated?.Invoke(fortress.Team);
        }

        public int GetCrowns(Team scorerTeam)
        {
            Team targetTeam = scorerTeam == Team.Player ? Team.Enemy : Team.Player;
            Tower fort = targetTeam == Team.Enemy ? enemyFortress : playerFortress;
            if (fort != null && fort.Health != null && !fort.Health.IsAlive)
                return 3;

            return CountDestroyedStructures(targetTeam);
        }

        private void ResolveByTimeout()
        {
            int playerDestroyedEnemy = CountDestroyedStructures(Team.Enemy);
            int enemyDestroyedPlayer = CountDestroyedStructures(Team.Player);

            if (playerDestroyedEnemy > enemyDestroyedPlayer)
            {
                EndMatch(MatchResult.Victory, $"Time's up! Towers destroyed: {playerDestroyedEnemy} vs {enemyDestroyedPlayer}");
                return;
            }

            if (enemyDestroyedPlayer > playerDestroyedEnemy)
            {
                EndMatch(MatchResult.Defeat, $"Time's up! Towers destroyed: {playerDestroyedEnemy} vs {enemyDestroyedPlayer}");
                return;
            }

            float playerHpSum = SumRemainingStructureHp(Team.Player);
            float enemyHpSum = SumRemainingStructureHp(Team.Enemy);

            if (playerHpSum > enemyHpSum)
                EndMatch(MatchResult.Victory, $"Time's up! Remaining HP: {Mathf.CeilToInt(playerHpSum)} vs {Mathf.CeilToInt(enemyHpSum)}");
            else if (enemyHpSum > playerHpSum)
                EndMatch(MatchResult.Defeat, $"Time's up! Remaining HP: {Mathf.CeilToInt(playerHpSum)} vs {Mathf.CeilToInt(enemyHpSum)}");
            else
                EndMatch(MatchResult.Draw, "Time's up! Equal towers and HP.");
        }

        private int CountDestroyedStructures(Team ownerTeam)
        {
            int count = 0;
            foreach (Tower t in GetTeamStructures(ownerTeam))
            {
                if (t != null && t.Health != null && !t.Health.IsAlive)
                    count++;
            }
            return count;
        }

        private float SumRemainingStructureHp(Team ownerTeam)
        {
            float sum = 0f;
            foreach (Tower t in GetTeamStructures(ownerTeam))
            {
                if (t != null && t.Health != null && t.Health.IsAlive)
                    sum += t.Health.CurrentHp;
            }
            return sum;
        }

        public IEnumerable<Tower> GetTeamStructures(Team ownerTeam)
        {
            if (ownerTeam == Team.Player)
            {
                yield return playerFortress;
                yield return playerLeftTower;
                yield return playerRightTower;
            }
            else
            {
                yield return enemyFortress;
                yield return enemyLeftTower;
                yield return enemyRightTower;
            }
        }

        private void EndMatch(MatchResult result, string reason)
        {
            if (IsMatchEnded)
                return;

            isMatchActive = false;
            IsMatchEnded = true;
            Result = result;
            ResultReason = reason;

            playerEnergy?.SetRunning(false);
            aiEnergy?.SetRunning(false);

            if (result == MatchResult.Victory)
                AudioManager.Instance?.PlayVictory();
            else
                AudioManager.Instance?.PlayDefeat();

            OnMatchEnded?.Invoke(result, reason);
        }

        public void RestartMatch()
        {
            Time.timeScale = 1f;
            Health.ActiveEntities.Clear();
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        public void WireReferences(
            EnergySystem pEnergy, EnergySystem eEnergy,
            CardSystem pDeck, CardSystem eDeck,
            AIController ai,
            Tower pFort, Tower pLeft, Tower pRight,
            Tower eFort, Tower eLeft, Tower eRight,
            Transform[] pLeftWps, Transform[] pRightWps,
            Transform[] eLeftWps, Transform[] eRightWps)
        {
            playerEnergy = pEnergy;
            aiEnergy = eEnergy;
            playerDeck = pDeck;
            aiDeck = eDeck;
            aiController = ai;
            playerFortress = pFort;
            playerLeftTower = pLeft;
            playerRightTower = pRight;
            enemyFortress = eFort;
            enemyLeftTower = eLeft;
            enemyRightTower = eRight;
            playerLeftWaypoints = pLeftWps;
            playerRightWaypoints = pRightWps;
            enemyLeftWaypoints = eLeftWps;
            enemyRightWaypoints = eRightWps;
        }
    }
}
