using System;
using UnityEngine;
using UnityEngine.AI;

namespace LastStand
{
    [RequireComponent(typeof(NavMeshAgent), typeof(CapsuleCollider))]
    public sealed class ZombieAgent : MonoBehaviour
    {
        [SerializeField] CharacterPose pose;
        [SerializeField] GameObject hitGlow;
        NavMeshAgent agent;
        CapsuleCollider hitbox;
        SurvivorController target;
        int damage;
        float nextAttack;
        float attackImpact;
        float nextPath;
        float hitGlowUntil;
        bool windingUp;

        const float AttackDistance = 1.58f;
        const float DetectDistance = 60;

        public int Health { get; private set; } = 68;
        public bool Alive => Health > 0;
        public Vector3 AimPoint => transform.position + Vector3.up * 1.22f;
        public event Action<ZombieAgent> Died;

        public void Configure(CharacterPose model, GameObject flash) { pose = model; hitGlow = flash; }

        void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            hitbox = GetComponent<CapsuleCollider>();
        }

        public void Initialize(SurvivorController player, float speed, int attackDamage)
        {
            target = player;
            damage = attackDamage;
            agent.speed = speed;
            agent.stoppingDistance = 1.15f;
        }

        void Update()
        {
            if (hitGlow.activeSelf && Time.time >= hitGlowUntil)
                hitGlow.SetActive(false);
            if (!Alive || target == null || !target.Alive || !agent.isOnNavMesh) return;
            Vector3 offset = (target.transform.position - transform.position).WithoutHeight();
            float distance = offset.magnitude;
            if (distance > DetectDistance) return;

            bool canReach = distance <= AttackDistance && !Physics.Linecast(
                transform.position + Vector3.up, target.transform.position + Vector3.up, 1, QueryTriggerInteraction.Ignore);
            agent.isStopped = canReach || windingUp;
            if (agent.isStopped)
            {
                if (offset.sqrMagnitude > .01f)
                    transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(offset), 520 * Time.deltaTime);
            }
            else if (Time.time >= nextPath)
            {
                agent.SetDestination(target.transform.position);
                nextPath = Time.time + .18f;
            }

            if (windingUp && Time.time >= attackImpact)
            {
                windingUp = false;
                if (canReach) target.Hurt(damage);
            }
            else if (!windingUp && canReach && Time.time >= nextAttack)
            {
                windingUp = true;
                attackImpact = Time.time + .32f;
                nextAttack = Time.time + 1.18f;
            }

            pose.SetMotion(agent.velocity.magnitude / agent.speed, windingUp);
        }

        public void TakeHit(int amount)
        {
            if (!Alive || amount <= 0) return;
            Health = Mathf.Max(0, Health - amount);
            if (Alive)
            {
                hitGlow.SetActive(true);
                hitGlowUntil = Time.time + .11f;
                return;
            }

            hitGlow.SetActive(false);
            agent.enabled = false;
            hitbox.enabled = false;
            pose.BeginDeath();
            Died?.Invoke(this);
            Destroy(gameObject, 6);
        }
    }
}
