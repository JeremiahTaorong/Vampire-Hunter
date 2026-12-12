using UnityEngine;
using VampireCombatTest;

namespace VampireHunter.Finale
{

public partial class ThroneRoomPresentation
{
    Transform gripFingers, gripFingertips, gripThumb;
    Quaternion looseFingers, looseFingertips, looseThumb;
    bool usesFormalSword;

    void CreateHeldWeapon()
    {
        if (rightHand == null) return;
        usesFormalSword = !mentor && TryUseFormalHunterWeapon();
        if (!usesFormalSword)
        {
            Mesh blade = Resources.Load<Mesh>("Combat/HunterDagger");
            if (blade == null) return;
            var weapon = new GameObject("Held Imported Steel Dagger");
            weapon.transform.SetParent(transform, false);
            weapon.AddComponent<MeshFilter>().sharedMesh = blade;
            weapon.AddComponent<MeshRenderer>().sharedMaterial = Resources.Load<Material>("Combat/HunterSteel");
            heldDagger = weapon.transform;
            daggerGrip = rightHand.Find("Dagger Grip");
        }

        bladeRibbon = ThroneRoomBladeRibbon.Create(transform);
        daggerHandOffset = daggerGrip != null ? daggerGrip.localRotation
            : Quaternion.Inverse(rightHand.rotation) * transform.rotation * Quaternion.Euler(0f, 0f, -15f);
        CacheGripBones();

        if (daggerGrip == null || usesFormalSword) return;
        foreach (var skin in dodgeSkins)
        {
            if (skin.sharedMesh == null) continue;
            daggerGripShape = skin.sharedMesh.GetBlendShapeIndex("Close Dagger Grip");
            if (daggerGripShape < 0) continue;
            daggerGripSkin = skin;
            break;
        }
    }

    bool TryUseFormalHunterWeapon()
    {
        var hunter = Resources.Load<CombatFighter>("FormalCombat/Hunter");
        if (!hunter || !hunter.motion || !hunter.motion.actor || !hunter.weapon) return false;
        var weapon = hunter.weapon;
        if (!weapon.hand || !weapon.socket || !weapon.sword || !weapon.skin || !weapon.skin.sharedMesh)
            return false;

        Transform sourceRoot = hunter.motion.actor.transform;
        Transform targetRoot = animator.transform;
        var skinTransform = MatchRigTransform(weapon.skin.transform, sourceRoot, targetRoot);
        var rootBone = MatchRigTransform(weapon.skin.rootBone, sourceRoot, targetRoot);
        if (!skinTransform || !rootBone || MatchRigTransform(weapon.hand, sourceRoot, targetRoot) != rightHand)
            return false;
        var skin = skinTransform.GetComponent<SkinnedMeshRenderer>();
        if (!skin) return false;

        // The two Hunter rigs share the same Avatar. Copy only the extra hand joints.
        Transform sourceFingers = weapon.hand.Find("Right Grip Fingers");
        if (sourceFingers != null)
        {
            Transform fingers = CopyGripTransform(sourceFingers, rightHand);
            CopyGripTransform(sourceFingers.Find("Right Grip Fingertips"), fingers);
        }
        CopyGripTransform(weapon.hand.Find("Right Grip Thumb"), rightHand);

        Transform[] sourceBones = weapon.skin.bones;
        var bones = new Transform[sourceBones.Length];
        for (int i = 0; i < bones.Length; i++)
        {
            bones[i] = MatchRigTransform(sourceBones[i], sourceRoot, targetRoot);
            if (bones[i] == null) return false;
        }

        skin.sharedMesh = weapon.skin.sharedMesh;
        skin.sharedMaterials = weapon.skin.sharedMaterials;
        skin.bones = bones;
        skin.rootBone = rootBone;
        skin.localBounds = weapon.skin.localBounds;

        daggerGrip = CopyGripTransform(weapon.socket, rightHand);
        heldDagger = Instantiate(weapon.sword, transform, false);
        heldDagger.name = weapon.sword.name;
        heldDagger.SetPositionAndRotation(daggerGrip.position, daggerGrip.rotation);
        foreach (Transform part in heldDagger.GetComponentsInChildren<Transform>(true))
            part.gameObject.layer = gameObject.layer;
        return true;
    }

    static Transform MatchRigTransform(Transform source, Transform sourceRoot, Transform targetRoot)
    {
        if (source == null) return null;
        if (source == sourceRoot) return targetRoot;
        Transform targetParent = MatchRigTransform(source.parent, sourceRoot, targetRoot);
        return targetParent != null ? targetParent.Find(source.name) : null;
    }

    static Transform CopyGripTransform(Transform source, Transform parent)
    {
        if (source == null) return null;
        Transform joint = parent.Find(source.name);
        if (joint == null)
        {
            joint = new GameObject(source.name).transform;
            joint.SetParent(parent, false);
        }
        joint.SetLocalPositionAndRotation(source.localPosition, source.localRotation);
        joint.localScale = source.localScale;
        return joint;
    }

    void CacheGripBones()
    {
        gripFingers = rightHand.Find("Right Grip Fingers");
        if (gripFingers == null) return;
        gripFingertips = gripFingers.Find("Right Grip Fingertips");
        gripThumb = rightHand.Find("Right Grip Thumb");
        looseFingers = gripFingers.localRotation;
        if (gripFingertips != null) looseFingertips = gripFingertips.localRotation;
        if (gripThumb != null) looseThumb = gripThumb.localRotation;
    }

    void SetDaggerGripClosed(bool closed)
    {
        if (gripFingers == null) return;
        gripFingers.localRotation = looseFingers * Quaternion.AngleAxis(closed ? -54f : 0f, Vector3.right);
        if (gripFingertips != null)
            gripFingertips.localRotation = looseFingertips * Quaternion.AngleAxis(closed ? -50f : 0f, Vector3.right);
        if (gripThumb != null)
            gripThumb.localRotation = closed ? looseThumb * Quaternion.Euler(-23f, 0f, 24f) : looseThumb;
    }

    Quaternion PactBladeRotation(Quaternion fallback)
    {
        Vector3 edge = transform.TransformDirection(new Vector3(0.28f, 0.91f, 0.30f)).normalized;
        if (rightForearm == null) return fallback;
        Vector3 fingers = Vector3.ProjectOnPlane(rightHand.position - rightForearm.position, edge);
        if (fingers.sqrMagnitude < 0.0001f) return fallback;
        return Quaternion.LookRotation(Vector3.Cross(fingers.normalized, edge), edge);
    }
}
}
