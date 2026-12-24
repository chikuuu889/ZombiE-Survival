using UnityEngine;
using UnityEngine.InputSystem;

namespace LastStand
{
    [RequireComponent(typeof(CharacterController))]
    public sealed class SurvivorController : MonoBehaviour
    {
        [SerializeField] Camera view;
        [SerializeField] FieldRifle rifle;
        [SerializeField] CharacterPose pose;
        [SerializeField] float speed = 6.25f;

        CharacterController controller;
        float yaw;
        float pitch = 7f;
        float verticalSpeed;
        bool triggerArmed;
        Vector3 spawn;
        Quaternion spawnRotation;

        public const int MaxHealth = 100;
        public int Health { get; private set; } = MaxHealth;
        public float LastHurt { get; private set; } = -100;
        public FieldRifle Rifle => rifle;
        public Camera View => view;
        public bool Alive => Health > 0;

        public void Configure(Camera camera, FieldRifle weapon, CharacterPose model)
        {
            view = camera;
            rifle = weapon;
            pose = model;
        }

        void Awake()
        {
            controller = GetComponent<CharacterController>();
            spawn = transform.position;
            spawnRotation = transform.rotation;
            yaw = transform.eulerAngles.y;
            PositionCamera();
        }

        public void ReadInput()
        {
            var keyboard = Keyboard.current;
            var mouse = Mouse.current;
            Vector2 move = Vector2.zero;
            if (keyboard != null)
            {
                move.x = (keyboard.dKey.isPressed ? 1 : 0) - (keyboard.aKey.isPressed ? 1 : 0);
                move.y = (keyboard.wKey.isPressed ? 1 : 0) - (keyboard.sKey.isPressed ? 1 : 0);
            }

            Step(move, mouse?.delta.ReadValue() ?? Vector2.zero, Time.deltaTime);
            if (keyboard?.rKey.wasPressedThisFrame == true)
                rifle.StartReload();
            if (mouse?.leftButton.isPressed != true) triggerArmed = true;
            else if (triggerArmed) rifle.TryFire();
        }

        public void RequireTriggerRelease() => triggerArmed = false;

        public void Step(Vector2 move, Vector2 lookDelta, float dt)
        {
            if (!Alive) return;

            yaw += lookDelta.x * .115f;
            pitch = Mathf.Clamp(pitch - lookDelta.y * .115f, -34, 62);
            transform.rotation = Quaternion.Euler(0, yaw, 0);

            Vector3 local = Vector3.ClampMagnitude(new Vector3(move.x, 0, move.y), 1);
            verticalSpeed = controller.isGrounded && verticalSpeed < 0 ? -2 : verticalSpeed - 24 * dt;
            controller.Move((transform.TransformDirection(local) * speed + Vector3.up * verticalSpeed) * dt);
            pose.SetMotion(controller.velocity.WithoutHeight().magnitude / speed, false);
            PositionCamera();
        }

        public void AimAt(Vector3 point)
        {
            // Solve the shoulder offset so the center reticle intersects the point.
            for (int i = 0; i < 4; i++)
            {
                Vector3 direction = (point - view.transform.position).normalized;
                yaw = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
                pitch = -Mathf.Asin(direction.y) * Mathf.Rad2Deg;
                transform.rotation = Quaternion.Euler(0, yaw, 0);
                PositionCamera();
            }
        }

        void PositionCamera()
        {
            Quaternion rotation = Quaternion.Euler(pitch, yaw, 0);
            Vector3 pivot = transform.position + Vector3.up * 1.62f;
            Vector3 offset = rotation * new Vector3(.8f, .22f, -3.2f);
            float distance = offset.magnitude;
            if (Physics.SphereCast(pivot, .18f, offset / distance, out var hit, distance, 1, QueryTriggerInteraction.Ignore))
                distance = Mathf.Max(.15f, hit.distance - .05f);

            view.transform.SetPositionAndRotation(pivot + offset.normalized * distance, rotation);
        }

        public void Hurt(int damage)
        {
            if (!Alive || damage <= 0) return;
            Health = Mathf.Max(0, Health - damage);
            LastHurt = Time.time;
            if (!Alive) pose.BeginDeath();
        }

        public void ResetToSpawn()
        {
            controller.enabled = false;
            transform.SetPositionAndRotation(spawn, spawnRotation);
            controller.enabled = true;
            yaw = spawnRotation.eulerAngles.y;
            pitch = 7;
            verticalSpeed = 0;
            Health = MaxHealth;
            LastHurt = -100;
            rifle.ResetAmmo();
            pose.ResetPose();
            PositionCamera();
        }
    }

    internal static class GroundVector
    {
        public static Vector3 WithoutHeight(this Vector3 value) => new(value.x, 0, value.z);
    }
}
