using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;
using VikingAI.Profiles;

namespace VikingAI.NPC.Affordances
{
    /// <summary>
    /// Manages non-Player NPC physical attachment to furniture pieces (Beds, Chairs, Benches, Stools, Thrones).
    /// Aligns position/rotation to mattress surface or chair attachment point, sets animator states,
    /// ignores furniture collision to prevent depenetration float/launch, and safely restores state on detach.
    /// </summary>
    public sealed class NpcAttachmentController : MonoBehaviour
    {
        private static readonly HashSet<Character> _attachedCharacters = new HashSet<Character>();

        private static readonly System.Action<Humanoid, bool, bool>? _showHandItems =
            AccessTools.MethodDelegate<System.Action<Humanoid, bool, bool>>(
                AccessTools.Method(typeof(Humanoid), "ShowHandItems", new[] { typeof(bool), typeof(bool) }));

        private Character _character = null!;
        private Rigidbody? _body;
        private CapsuleCollider? _collider;
        private ZSyncAnimation? _zanim;
        private ZNetView? _nview;

        private Bed? _targetBed;
        private Transform? _attachPoint;
        private Collider[]? _ignoredColliders;
        private string _attachAnimation = "";
        private Vector3 _detachOffset;
        private bool _isBed;
        private bool _attached;

        public bool IsAttached => _attached;
        public Transform? CurrentAttachPoint => _attachPoint;

        public static bool IsCharacterAttached(Character? character)
        {
            return character != null && _attachedCharacters.Contains(character);
        }

        private void Awake()
        {
            _character = GetComponent<Character>();
            _body = GetComponent<Rigidbody>();
            _collider = GetComponent<CapsuleCollider>();
            _zanim = GetComponent<ZSyncAnimation>();
            _nview = GetComponent<ZNetView>();
        }

        private void LateUpdate()
        {
            if (!_attached) return;

            if (_isBed && _targetBed == null)
            {
                Detach();
                return;
            }
            if (!_isBed && _attachPoint == null)
            {
                Detach();
                return;
            }

            if (_isBed && _targetBed != null)
            {
                // Align directly on top of the bed mattress center along the bed's lengthwise axis
                transform.position = _targetBed.transform.position + Vector3.up * 0.45f;
                transform.rotation = _targetBed.transform.rotation;
            }
            else if (_attachPoint != null)
            {
                transform.position = _attachPoint.position;
                transform.rotation = _attachPoint.rotation;
            }

            if (_body != null)
            {
                _body.useGravity = false;
                _body.linearVelocity = Vector3.zero;
                _body.angularVelocity = Vector3.zero;
            }
        }

        public void AttachChair(Chair chair)
        {
            if (_attached)
            {
                Detach();
            }

            if (chair == null) return;

            Transform attachPoint = chair.m_attachPoint != null ? chair.m_attachPoint : chair.transform;
            string anim = !string.IsNullOrEmpty(chair.m_attachAnimation) ? chair.m_attachAnimation : "attach_chair";

            _targetBed = null;
            _attachPoint = attachPoint;
            _attachAnimation = anim;
            _detachOffset = chair.m_detachOffset;
            _isBed = false;
            _attached = true;
            _attachedCharacters.Add(_character);

            transform.position = attachPoint.position;
            transform.rotation = attachPoint.rotation;

            if (_body != null)
            {
                _body.useGravity = false;
                _body.linearVelocity = Vector3.zero;
                _body.angularVelocity = Vector3.zero;
            }

            if (_collider != null)
            {
                _ignoredColliders = chair.gameObject.GetComponentsInChildren<Collider>();
                for (int i = 0; i < _ignoredColliders.Length; i++)
                {
                    Collider c = _ignoredColliders[i];
                    if (c != null && c != _collider)
                    {
                        Physics.IgnoreCollision(_collider, c, true);
                    }
                }
            }

            if (_character is Humanoid hum)
            {
                hum.HideHandItems();
            }

            if (!string.IsNullOrEmpty(anim) && _zanim != null)
            {
                _zanim.SetBool(anim, true);
            }
        }

        public void AttachBed(Bed bed)
        {
            if (_attached)
            {
                Detach();
            }

            if (bed == null) return;

            // Position directly atop the mattress center rather than the side floor spawnpoint
            Vector3 mattressPos = bed.transform.position + Vector3.up * 0.45f;
            Quaternion mattressRot = bed.transform.rotation;

            _targetBed = bed;
            _attachPoint = null;
            _attachAnimation = "attach_bed";
            _detachOffset = new Vector3(0f, 0.2f, 0f);
            _isBed = true;
            _attached = true;
            _attachedCharacters.Add(_character);

            transform.position = mattressPos;
            transform.rotation = mattressRot;

            if (_body != null)
            {
                _body.useGravity = false;
                _body.linearVelocity = Vector3.zero;
                _body.angularVelocity = Vector3.zero;
            }

            if (_collider != null)
            {
                _ignoredColliders = bed.gameObject.GetComponentsInChildren<Collider>();
                for (int i = 0; i < _ignoredColliders.Length; i++)
                {
                    Collider c = _ignoredColliders[i];
                    if (c != null && c != _collider)
                    {
                        Physics.IgnoreCollision(_collider, c, true);
                    }
                }
            }

            if (_character is Humanoid hum)
            {
                hum.HideHandItems();
            }

            if (_zanim != null)
            {
                _zanim.SetBool("attach_bed", true);
            }

            if (_nview != null && _nview.IsValid())
            {
                _nview.GetZDO()?.Set(ZDOVars.s_inBed, true);
            }
        }

        public void Detach()
        {
            if (!_attached) return;

            if (_ignoredColliders != null && _collider != null)
            {
                for (int i = 0; i < _ignoredColliders.Length; i++)
                {
                    Collider c = _ignoredColliders[i];
                    if (c != null && c != _collider)
                    {
                        Physics.IgnoreCollision(_collider, c, false);
                    }
                }
                _ignoredColliders = null;
            }

            if (!string.IsNullOrEmpty(_attachAnimation) && _zanim != null)
            {
                _zanim.SetBool(_attachAnimation, false);
            }

            if (_isBed && _nview != null && _nview.IsValid())
            {
                _nview.GetZDO()?.Set(ZDOVars.s_inBed, false);
            }

            if (_character != null && !_character.IsDead() && _character is Humanoid hum)
            {
                _showHandItems?.Invoke(hum, false, true);
            }

            if (_body != null)
            {
                _body.useGravity = true;
            }

            if (_targetBed != null && _targetBed.m_spawnPoint != null)
            {
                // When waking from bed, step safely onto the bed's designated spawnpoint beside the bed
                transform.position = _targetBed.m_spawnPoint.position;
                transform.rotation = _targetBed.m_spawnPoint.rotation;
            }
            else if (_attachPoint != null && _detachOffset != Vector3.zero)
            {
                transform.position = _attachPoint.TransformPoint(_detachOffset);
            }

            _attached = false;
            if (_character != null)
            {
                _attachedCharacters.Remove(_character);
            }
            _targetBed = null;
            _attachPoint = null;
            _attachAnimation = "";
            _isBed = false;
        }

        public static NpcAttachmentController GetOrCreate(Character character)
        {
            NpcAttachmentController ctrl = character.GetComponent<NpcAttachmentController>();
            if (ctrl == null)
            {
                ctrl = character.gameObject.AddComponent<NpcAttachmentController>();
            }
            return ctrl;
        }

        public static void AttachToBed(Character character, Bed bed)
        {
            if (character == null || bed == null) return;
            GetOrCreate(character).AttachBed(bed);
        }

        public static void AttachToChair(Character character, Chair chair)
        {
            if (character == null || chair == null) return;
            GetOrCreate(character).AttachChair(chair);
        }

        public static void Detach(Character character)
        {
            if (character == null) return;
            character.GetComponent<NpcAttachmentController>()?.Detach();
        }

        private void OnDestroy()
        {
            if (_character != null)
            {
                _attachedCharacters.Remove(_character);
            }
            Detach();
        }
    }
}
