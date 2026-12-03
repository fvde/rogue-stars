using System;
using System.Collections.Generic;
using RogueStars.Client.UiKit;
using UnityEngine;
using UnityEngine.UI;

namespace RogueStars.Client.World.Anim
{
    /// <summary>
    /// The worm seated IN its mount (owner 2026-12-03: "insert the worm into the seat in such a way that the worm is cut off at
    /// the precise edge of the seat, as if sitting inside; roughly where the hero skin begins, the worm should stick out; fixate
    /// the mount to the animated worm").
    /// <para>Each mount's art comes with its measured seat (tools/art/mount_seats.py → Art/Slice/Mounts/mount_seats.json: the
    /// seat cushion's box and the cockpit rim's height over the seat's middle) and its front layer (Art/Slice/Mounts/Front: the
    /// mount's pixels below the rim — the hull in front of a seated worm). The whole mount is drawn behind the worm's rig, the
    /// front layer in front of it: the worm is cut exactly at the rim. The rim stands <see cref="RimRig"/> rig units over the
    /// worm's ground point (just under where the hero costumes begin), the seat <see cref="SeatRig"/> rig units wide (the worm's
    /// body and a little: the mount barely adds to the worm's footprint).</para>
    /// <para>Both layers live in containers that copy the rig view's rect (its pivot on the worm's ground point, mirrored like
    /// the rig), one before the view (behind), one after it (in front), and follow the rig's hips bone every frame: the mount
    /// moves and tilts with the worm through every clip.</para>
    /// </summary>
    public sealed class MountSeat : MonoBehaviour
    {
        /// <summary>The rim's height over the worm's ground point and the seat cushion's width (rig units).</summary>
        public const float RimRig = 0.95f, SeatRig = 0.8f; // 0.66 → 0.95 (owner 2026-12-03: deeper, cut where the hero costumes start)
        /// <summary>
        /// The mount's size limits (rig units; the plain worm with its arms out is about 2.6 wide): the whole mount at most
        /// <see cref="MaxWidthRig"/> wide and <see cref="MaxBelowRig"/> deep under the rim, so a mounted worm takes barely more room
        /// than the worm (owner 2026-12-03); long mounts with small cockpits get a seat a little narrower than the worm then.
        /// </summary>
        public const float MaxWidthRig = 3.2f, MaxBelowRig = 1.3f;
        /// <summary>How far the mount tilts with the worm's hips (degrees).</summary>
        public const float MaxTilt = 15f;

        /// <summary>UI px per art px of a mount (its seat, its width and its depth under the rim within their limits).</summary>
        private static float ScaleOf(SeatInfo info, float unit) =>
            unit * Mathf.Min(SeatRig / Mathf.Max(1, info.seat[2] - info.seat[0]),
                Mathf.Min(MaxWidthRig / Mathf.Max(1, info.w), MaxBelowRig / Mathf.Max(1, info.h - info.rimY)));

        [Serializable] private sealed class SeatInfo { public string id; public float w, h; public float[] seat; public float seatMidX, rimY; }
        [Serializable] private sealed class SeatFile { public SeatInfo[] mounts; }

        private static Dictionary<string, SeatInfo> _seats;

        private static SeatInfo Info(string mountId)
        {
            if (_seats == null)
            {
                _seats = new Dictionary<string, SeatInfo>();
                var ta = Resources.Load<TextAsset>(ArtCatalog.SliceMounts + "/mount_seats");
                if (ta != null) foreach (var s in JsonUtility.FromJson<SeatFile>(ta.text).mounts) _seats[s.id] = s;
            }
            return mountId != null && _seats.TryGetValue(mountId, out var i) ? i : null;
        }

        /// <summary>Whether a mount has its measured seat and front layer (else the caller keeps the old overlay).</summary>
        public static bool Has(string mountId) => Info(mountId) != null && Front(mountId) != null && ArtCatalog.SliceMount(mountId) != null;

        public static Sprite Front(string mountId) => string.IsNullOrEmpty(mountId) ? null : ArtCatalog.Load(ArtCatalog.SliceMounts + "/Front/" + mountId + "_front");

        private RectTransform _raw, _back, _front;
        private RectTransform _backImg, _frontImg;
        private Transform _hips, _stage, _tail;
        private Vector3 _rest;
        private float _restAngle, _unit;
        private SeatInfo _info;

        /// <summary>
        /// Seats <paramref name="rig"/>'s worm in mount <paramref name="mountId"/>. Returns how far (UI px, in the worm image's
        /// space) the mount reaches below the worm's ground point — a caller moves the worm's HP bars down by it — or -1 when the
        /// mount has no measured seat (nothing done).
        /// </summary>
        public static float Seat(UiWormRig rig, string mountId)
        {
            var info = Info(mountId);
            if (rig == null || rig.Raw == null || info == null) return -1;
            var raw = rig.Raw.rectTransform;
            var parent = (RectTransform)raw.parent;
            var host = raw.gameObject.AddComponent<MountSeat>();
            host._info = info;
            host._raw = raw;
            host._back = Container(parent, "MountBack", raw.GetSiblingIndex());
            host._front = Container(parent, "MountFront", raw.GetSiblingIndex() + 1);
            host._backImg = Layer(host._back, "Mount", ArtCatalog.SliceMount(mountId), info);
            host._frontImg = Layer(host._front, "MountRim", Front(mountId), info);
            host._stage = rig.Actor != null ? rig.Actor.transform.parent : null;
            host._hips = rig.Actor != null ? Find(rig.Actor.transform, "hips") : null;
            host._tail = rig.Actor != null ? Find(rig.Actor.transform, "tail1") : null;
            if (host._hips != null)
            {
                host._rest = host._stage.InverseTransformPoint(host._hips.position);
                host._restAngle = host._hips.eulerAngles.z;
            }
            rig.Actor?.ShowShadow(false); // seated: the mount is under it, not the ground
            host.Sync();
            float k = ScaleOf(info, host._unit);
            return Mathf.Max(0, (info.h - info.rimY) * k - RimRig * host._unit);
        }

        private static RectTransform Container(RectTransform parent, string name, int index)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.SetSiblingIndex(index);
            return rt;
        }

        private static RectTransform Layer(RectTransform container, string name, Sprite sprite, SeatInfo info)
        {
            var img = new GameObject(name, typeof(RectTransform)).AddComponent<Image>();
            img.raycastTarget = false;
            img.sprite = sprite;
            var rt = img.rectTransform;
            rt.SetParent(container, false);
            // the pivot on the seat's middle at the rim (art px from the top → UI pivot from the bottom)
            rt.pivot = new Vector2(info.seatMidX / info.w, 1 - info.rimY / info.h);
            return rt;
        }

        private static Transform Find(Transform t, string name)
        {
            if (t.name == name) return t;
            for (int i = 0; i < t.childCount; i++) { var f = Find(t.GetChild(i), name); if (f != null) return f; }
            return null;
        }

        /// <summary>Seated, the tail is tucked away inside the mount (it would curl up out of the cockpit beside the body).</summary>
        public const float TuckedTail = 0.02f;

        private void LateUpdate()
        {
            if (_tail != null) _tail.localScale = Vector3.one * TuckedTail; // after the clip posed it
            Sync();
        }

        /// <summary>The containers copy the rig view's rect; the layers sit on the seat point, moved and tilted with the hips.</summary>
        private void Sync()
        {
            if (_raw == null || _back == null || _front == null) return;
            foreach (var c in new[] { _back, _front })
            {
                c.anchorMin = _raw.anchorMin; c.anchorMax = _raw.anchorMax; c.pivot = _raw.pivot;
                // the rig is mirrored (it faces right, the art left): the mount keeps its own facing, nose towards the enemy
                c.sizeDelta = _raw.sizeDelta; c.anchoredPosition = _raw.anchoredPosition;
                c.localScale = new Vector3(Mathf.Abs(_raw.localScale.x), _raw.localScale.y, _raw.localScale.z);
                c.localRotation = _raw.localRotation;
            }
            _unit = _raw.rect.height / UiWormRig.View.height; // UI px per rig unit
            float k = ScaleOf(_info, _unit);
            var size = new Vector2(_info.w * k, _info.h * k);
            float mirror = Mathf.Sign(_raw.localScale.x); // the hips move in the rig's (mirrored) frame
            var follow = Vector2.zero; float tilt = 0;
            if (_hips != null && _stage != null)
            {
                var p = _stage.InverseTransformPoint(_hips.position) - _rest;
                follow = new Vector2(p.x * mirror, p.y) * _unit;
                // the vehicle stays mostly level while the worm sways inside it (a 60° victory lean tipped the whole mount over)
                tilt = Mathf.Clamp(Mathf.DeltaAngle(_restAngle, _hips.eulerAngles.z) * mirror, -MaxTilt, MaxTilt);
            }
            foreach (var img in new[] { _backImg, _frontImg })
            {
                img.anchorMin = img.anchorMax = _raw.pivot; // the container's pivot: the worm's ground point
                img.sizeDelta = size;
                img.anchoredPosition = new Vector2(0, RimRig * _unit) + follow;
                img.localRotation = Quaternion.Euler(0, 0, tilt);
            }
        }

        private void OnDestroy()
        {
            if (_tail != null) _tail.localScale = Vector3.one;
            if (_back != null) Destroy(_back.gameObject);
            if (_front != null) Destroy(_front.gameObject);
        }
    }
}
