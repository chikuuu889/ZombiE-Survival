using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace LastStand
{
    public sealed class WaveDirector : MonoBehaviour
    {
        [SerializeField] ZombieAgent prefab;
        [SerializeField] Transform[] gates;
        [Tooltip("One entry per wave. Each value is the number of infected to spawn.")]
        [SerializeField] int[] waves;
        [Header("Infected tuning")]
        [Min(.1f)]
        [SerializeField] float speed;
        [Min(1)]
        [SerializeField] int damage;

        const float OpeningDelay = 2.5f;
        const float BetweenWaves = 5f;
        const float SpawnInterval = .53f;
        const float PlayerClearance = 3.75f;
        const int OccupiedLayers = (1 << 0) | (1 << 8) | (1 << 9);

        readonly List<ZombieAgent> living = new();
        SurvivorController player;
        float nextSpawn;
        int pending;
        int gateIndex;

        public int WaveNumber { get; private set; }
        public int WaveCount => waves.Length;
        public int Kills { get; private set; }
        public int Total { get; private set; }
        public int Left => living.Count + pending;
        public float Countdown => Mathf.Max(0, nextSpawn - Time.time);
        public bool Cleared => Kills == Total;
        public IReadOnlyList<ZombieAgent> Living => living;

        public void Configure(ZombieAgent model, Transform[] points, int[] counts, float runSpeed, int attackDamage)
        {
            prefab = model;
            gates = points;
            waves = counts;
            speed = runSpeed;
            damage = attackDamage;
        }

        void Awake()
        {
            foreach (int count in waves) Total += count;
        }

        public void Begin(SurvivorController survivor)
        {
            WaveNumber = 0;
            Kills = 0;
            pending = 0;
            nextSpawn = Time.time + OpeningDelay;
            player = survivor;
        }

        public void Tick()
        {
            if (Cleared || Time.time < nextSpawn) return;
            if (Left == 0 && WaveNumber < waves.Length)
            {
                pending = waves[WaveNumber++];
            }

            if (pending == 0) return;
            if (TryGetSpawn(out var position, out var rotation))
            {
                ZombieAgent zombie = Instantiate(prefab, position, rotation, transform);
                zombie.Initialize(player, speed, damage);
                zombie.Died += OnDeath;
                living.Add(zombie);
                pending--;
            }
            nextSpawn = Time.time + SpawnInterval;
        }

        bool TryGetSpawn(out Vector3 position, out Quaternion rotation)
        {
            for (int attempt = 0; attempt < gates.Length; attempt++)
            {
                Transform gate = gates[gateIndex];
                gateIndex = (gateIndex + 1) % gates.Length;
                if (!NavMesh.SamplePosition(gate.position, out var point, .6f, NavMesh.AllAreas)) continue;
                if ((player.transform.position - point.position).sqrMagnitude < PlayerClearance * PlayerClearance) continue;
                if (Physics.CheckCapsule(point.position + Vector3.up * .7f, point.position + Vector3.up * 1.4f,
                    .4f, OccupiedLayers, QueryTriggerInteraction.Ignore)) continue;

                position = point.position;
                rotation = gate.rotation;
                return true;
            }

            position = default;
            rotation = default;
            return false;
        }

        void OnDeath(ZombieAgent zombie)
        {
            zombie.Died -= OnDeath;
            if (!living.Remove(zombie)) return;
            Kills++;
            if (Left == 0) nextSpawn = Time.time + BetweenWaves;
        }
    }
}
