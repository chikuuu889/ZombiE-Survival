using UnityEngine;

namespace LastStand
{
    public sealed class FieldRifle : MonoBehaviour
    {
        public const int Capacity = 18;
        public const int StartingReserve = 108;
        public const float Range = 46;
        const int DamagePerRound = 34;
        const int WorldGeometry = 1 << 0;
        const int InfectedHitboxes = 1 << 9;
        const float ShotInterval = .12f;
        const float ReloadSeconds = 1.15f;
        const float DryFireInterval = .25f;
        const float TracerSeconds = .045f;

        [Header("Scene references")]
        [SerializeField] Camera view;
        [SerializeField] Transform muzzle;
        [SerializeField] LineRenderer tracer;
        [SerializeField] AudioSource speaker;
        [Header("Audio")]
        [SerializeField] AudioClip shot;
        [SerializeField] AudioClip reload;
        [SerializeField] AudioClip empty;
        [SerializeField] AudioClip impact;

        float nextShot;
        float reloadUntil;
        float tracerUntil;

        public int Magazine { get; private set; } = Capacity;
        public int Reserve { get; private set; } = StartingReserve;
        public bool IsReloading { get; private set; }
        public float ReloadProgress => Mathf.Clamp01(1 - (reloadUntil - Time.time) / ReloadSeconds);
        public float HitUntil { get; private set; }
        public bool LastHitWasKill { get; private set; }

        public void Configure(Camera camera, Transform barrel, LineRenderer line, AudioSource source,
            AudioClip shootClip, AudioClip reloadClip, AudioClip emptyClip, AudioClip hitClip)
        {
            view = camera;
            muzzle = barrel;
            tracer = line;
            speaker = source;
            shot = shootClip;
            reload = reloadClip;
            empty = emptyClip;
            impact = hitClip;
        }

        void Update()
        {
            if (IsReloading && Time.time >= reloadUntil)
            {
                int loaded = Mathf.Min(Capacity - Magazine, Reserve);
                Magazine += loaded;
                Reserve -= loaded;
                IsReloading = false;
            }

            if (tracer.enabled && Time.time >= tracerUntil)
                tracer.enabled = false;
        }

        public bool StartReload()
        {
            if (IsReloading || Reserve == 0 || Magazine == Capacity) return false;
            IsReloading = true;
            reloadUntil = Time.time + ReloadSeconds;
            speaker.PlayOneShot(reload, .65f);
            return true;
        }

        public bool TryFire()
        {
            if (IsReloading || Time.time < nextShot) return false;
            if (Magazine == 0)
            {
                speaker.PlayOneShot(empty, .45f);
                nextShot = Time.time + DryFireInterval;
                return false;
            }

            nextShot = Time.time + ShotInterval;
            Magazine--;
            speaker.PlayOneShot(shot, .57f);
            tracer.SetPosition(0, muzzle.position);
            tracer.SetPosition(1, ResolveShot());
            tracer.enabled = true;
            tracerUntil = Time.time + TracerSeconds;
            return true;
        }

        Vector3 ResolveShot()
        {
            Ray aim = view.ViewportPointToRay(new Vector3(.5f, .5f));
            bool hit = Physics.Raycast(aim, out var target, Range, WorldGeometry | InfectedHitboxes,
                QueryTriggerInteraction.Ignore);
            Vector3 end = hit ? target.point : aim.GetPoint(Range);

            // Intervening cover at the barrel can still stop a shoulder-camera shot.
            if (Physics.Linecast(muzzle.position, end, out var obstruction, WorldGeometry, QueryTriggerInteraction.Ignore))
                return obstruction.point;

            if (hit && target.collider.GetComponentInParent<ZombieAgent>() is ZombieAgent zombie && zombie.Alive)
            {
                zombie.TakeHit(DamagePerRound);
                LastHitWasKill = !zombie.Alive;
                HitUntil = Time.time + .21f;
                speaker.PlayOneShot(impact, .45f);
            }

            return end;
        }

        public void ResetAmmo()
        {
            Magazine = Capacity;
            Reserve = StartingReserve;
            IsReloading = false;
            nextShot = 0;
            HitUntil = 0;
            tracer.enabled = false;
        }

        public bool Restock()
        {
            if (Reserve == StartingReserve) return false;
            Reserve = StartingReserve;
            return true;
        }
    }
}
