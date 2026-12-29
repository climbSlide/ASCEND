using UnityEngine;
using UnityEngine.AI;
using Unity.FPS.Game;

namespace Unity.FPS.Gameplay
{
    [RequireComponent(typeof(NavMeshAgent), typeof(Health), typeof(AudioSource))]
    public class SimpleZombie : MonoBehaviour
    {
        [Header("Visuals")]
        [Tooltip("Transform of the 3D model that faces the direction of travel. If null, the first MeshRenderer child is used.")]
        public Transform ModelTransform;

        [Header("Audio")]
        public AudioClip ShuffleSound;
        public AudioClip GroanSound;
        public float AudioInterval = 5f;

        [Header("Movement")]
        [Tooltip("How quickly the zombie turns to face the player while attacking (degrees per second)")]
        public float TurnSpeed = 360f;

        [Header("Shamble Animation")]
        [Tooltip("How fast the body bobs up and down while walking")]
        public float BobFrequency = 6f;
        [Tooltip("How high the body bobs while walking")]
        public float BobHeight = 0.06f;
        [Tooltip("How far the body leans forward while walking")]
        public float LeanAngle = 0f;
        [Tooltip("How much the body rocks forward/back on each step - this makes the arms/hands swing naturally")]
        public float RockAngle = 5f;
        [Tooltip("How much the body waddles side to side while walking")]
        public float WaddleAngle = 2f;

        [Header("Combat")]
        public float AttackRange = 1.5f;
        public float AttackDamage = 5f;
        public float AttackInterval = 1.5f;

        private NavMeshAgent m_Agent;
        private Health m_Health;
        private AudioSource m_AudioSource;
        private Transform m_PlayerTransform;
        private Health m_PlayerHealth;
        private float m_LastAttackTime;
        private float m_LastAudioTime;
        private Vector3 m_ModelBaseLocalPos;
        private Quaternion m_ModelBaseLocalRot;

        void Start()
        {
            m_Agent = GetComponent<NavMeshAgent>();
            m_Health = GetComponent<Health>();
            m_AudioSource = GetComponent<AudioSource>();

            ResolveModelTransform();
            if (ModelTransform != null)
            {
                m_ModelBaseLocalPos = ModelTransform.localPosition;
                m_ModelBaseLocalRot = ModelTransform.localRotation;
            }

            GameObject player = GameObject.FindWithTag("Player");
            if (player == null)
            {
                player = GameObject.Find("Player");
            }

            if (player)
            {
                m_PlayerTransform = player.transform;
                m_PlayerHealth = player.GetComponent<Health>();
            }

            m_Health.OnDie += OnDie;
            m_LastAudioTime = Time.time + Random.Range(0f, AudioInterval);

            FacePlayer();
        }

        void ResolveModelTransform()
        {
            if (ModelTransform != null) return;

            var meshRenderer = GetComponentInChildren<MeshRenderer>();
            if (meshRenderer != null)
                ModelTransform = meshRenderer.transform;
        }

        void Update()
        {
            if (m_Health.CurrentHealth <= 0 || m_PlayerTransform == null)
            {
                if (m_Agent.enabled && !m_Agent.isStopped) m_Agent.isStopped = true;
                return;
            }

            float distanceToPlayer = HorizontalDistanceToPlayer();

            if (distanceToPlayer <= AttackRange)
                Attack();
            else
                MoveTowardsPlayer();

            HandleRandomAudio();
            AnimateModel();
        }

        float HorizontalDistanceToPlayer()
        {
            Vector3 diff = m_PlayerTransform.position - transform.position;
            diff.y = 0f;
            return diff.magnitude;
        }

        void MoveTowardsPlayer()
        {
            m_Agent.isStopped = false;
            m_Agent.SetDestination(m_PlayerTransform.position);
        }

        void Attack()
        {
            m_Agent.isStopped = true;

            // Always face the player while attacking
            FacePlayer();

            if (Time.time - m_LastAttackTime >= AttackInterval)
            {
                m_LastAttackTime = Time.time;
                if (m_PlayerHealth)
                {
                    m_PlayerHealth.TakeDamage(AttackDamage, gameObject);
                }

                if (GroanSound)
                    m_AudioSource.PlayOneShot(GroanSound);
            }
        }

        void FacePlayer()
        {
            if (m_PlayerTransform == null) return;

            Vector3 toPlayer = m_PlayerTransform.position - transform.position;
            toPlayer.y = 0f;
            if (toPlayer.sqrMagnitude < 0.0001f) return;

            Quaternion target = Quaternion.LookRotation(toPlayer);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, target, TurnSpeed * Time.deltaTime);
        }

        void HandleRandomAudio()
        {
            if (Time.time - m_LastAudioTime >= AudioInterval)
            {
                m_LastAudioTime = Time.time;
                if (ShuffleSound)
                    m_AudioSource.PlayOneShot(ShuffleSound);
            }
        }

        void AnimateModel()
        {
            if (ModelTransform == null) return;

            float speed01 = Mathf.Clamp01(m_Agent.velocity.magnitude / Mathf.Max(m_Agent.speed, 0.01f));

            if (speed01 > 0.05f)
            {
                // Natural shamble gait: one rhythm drives bob, rock and waddle
                float t = Time.time * BobFrequency;
                float step = Mathf.Sin(t * Mathf.PI); // -1..1 per step
                Vector3 pos = m_ModelBaseLocalPos;
                pos.z += Mathf.Abs(step) * BobHeight * speed01;
                ModelTransform.localPosition = pos;

                // Rock forward/back with every step so the arms/hands swing,
                // plus a gentle waddle. Composed on top of the base rotation.
                float rock = RockAngle * step * speed01;
                float waddle = Mathf.Sin(t * 0.5f) * WaddleAngle * speed01;
                Quaternion lean = m_ModelBaseLocalRot * Quaternion.Euler(rock, waddle, LeanAngle * speed01);
                ModelTransform.localRotation = Quaternion.Slerp(ModelTransform.localRotation, lean, Time.deltaTime * 8f);
            }
            else
            {
                // Settle back to rest (base pose, not identity!)
                ModelTransform.localPosition = Vector3.Lerp(ModelTransform.localPosition, m_ModelBaseLocalPos, Time.deltaTime * 8f);
                ModelTransform.localRotation = Quaternion.Slerp(ModelTransform.localRotation, m_ModelBaseLocalRot, Time.deltaTime * 8f);
            }
        }

        void OnDie()
        {
            m_Agent.enabled = false;
            if (GroanSound)
                m_AudioSource.PlayOneShot(GroanSound);
            Destroy(gameObject, 2f);
        }
    }
}