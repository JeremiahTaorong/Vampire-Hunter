using System.Collections;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace VampireCombatTest
{
    // The chapter objects still own their NavMesh, save data, and narrative events.
    [DefaultExecutionOrder(-80)]
    public sealed class FormalCombat : MonoBehaviour
    {
        public CombatArena Arena { get; private set; }
        public CombatFighter Hunter => Arena ? Arena.hero : null;
        public bool HolyWaterUnlocked { get; private set; }
        public bool SilverDashUnlocked { get; private set; }
        public float HolyWaterCooldown => Hunter ? Hunter.HolyWaterRemaining : 0f;
        public float SilverDashCooldown => Hunter ? Hunter.SilverDashRemaining : 0f;
        DemoMovement movement;
        DemoHealth health;
        Material vfxMaterial, particleMaterial;
        AudioClip dashTone, holyTone;
        float silverBoltReadyAt;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register()
        {
            SceneManager.sceneLoaded -= Install;
            SceneManager.sceneLoaded += Install;
        }

        static void Install(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != CourtyardRegionLink.OrbitPrologueScene &&
                scene.name != CourtyardLibraryConnection.FormalScene) return;
            var player = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<DemoMovement>())
                .FirstOrDefault();
            if (!player || player.GetComponent<FormalCombat>()) return;
            var hunter = Resources.Load<CombatFighter>("FormalCombat/Hunter");
            var zombie = Resources.Load<CombatFighter>("FormalCombat/Zombie");
            var beast = Resources.Load<CombatFighter>("FormalCombat/BloodBeast");
            var camera = Camera.main;
            if (!hunter || !zombie || !beast || !camera || !camera.TryGetComponent(out DemoCamera orbit))
            {
                Debug.LogError("Formal combat requires the three authored actor prefabs and the chapter camera.");
                return;
            }
            player.gameObject.AddComponent<FormalCombat>().Bind(player, orbit, hunter, zombie, beast);
        }

        void Bind(DemoMovement player, DemoCamera camera, CombatFighter hunter, CombatFighter zombie, CombatFighter beast)
        {
            movement = player;
            health = GetComponent<DemoHealth>();
            Arena = new GameObject("Chapter combat").AddComponent<CombatArena>();
            SceneManager.MoveGameObjectToScene(Arena.gameObject, gameObject.scene);
            Arena.InChapter = true;
            Arena.ChapterCamera = camera;
            Arena.view = camera.GetComponent<Camera>();
            Arena.hero = BindActor(player.gameObject, hunter, health.maxHealth, health.Health);
            Hunter.ChapterHealthChanged += fighter => health.ApplyCombatHealth(Mathf.CeilToInt(fighter.health));
            Hunter.HolyWaterReleased += OnHolyWaterReleased;
            Hunter.SilverDashStarted += OnSilverDashStarted;
            Hunter.SilverDashHit += OnSilverDashHit;
            movement.Combat = this;
            camera.ChapterCombat = Arena;
            if (TryGetComponent(out DemoPrologueFlow prologue))
            {
                Arena.enemies = new[] { BindEnemy(prologue.enemy.GetComponent<DemoEnemy>(), zombie, true) };
                var save = CourtyardSave.Read();
                SetSkillsUnlocked(prologue.Current != DemoPrologueFlow.Stage.Investigate && save.holyWaterUnlocked, save.silverDashUnlocked);
            }
            else
            {
                var courtyard = GetComponent<CourtyardChapter>();
                Arena.enemies = new[] { BindEnemy(courtyard.thrall, zombie, false), BindEnemy(courtyard.beast, beast, false) };
                SetSkillsUnlocked(courtyard.HolyWaterUnlocked, courtyard.SilverDashUnlocked);
            }
        }

        public void SetSkillsUnlocked(bool holyWater, bool silverDash)
        {
            HolyWaterUnlocked = holyWater;
            SilverDashUnlocked = silverDash;
        }

        CombatFighter BindEnemy(DemoEnemy enemy, CombatFighter model, bool active)
        {
            var actor = BindActor(enemy.gameObject, model, model.maxHealth, model.maxHealth);
            actor.hasControl = active;
            actor.body.enabled = active;
            enemy.BindCombat(actor);
            if (enemy.TryGetComponent(out DemoZombieVisual visual)) visual.enabled = false;
            if (enemy.TryGetComponent(out CourtyardEnemyAttack oldAttack)) oldAttack.enabled = false;
            return actor;
        }

        CombatFighter BindActor(GameObject owner, CombatFighter model, float maximum, float hp)
        {
            var instance = Instantiate(model.gameObject, owner.transform);
            instance.name = model.name + " Combat Actor";
            instance.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            var fighter = instance.GetComponent<CombatFighter>();
            var agent = owner.GetComponent<NavMeshAgent>();
            var actor = fighter.transform;
            agent.updateRotation = false;
            fighter.arena = Arena;
            fighter.maxHealth = maximum;
            fighter.health = hp;
            fighter.ChapterMove = step =>
            {
                if (!agent.enabled || !agent.isOnNavMesh) return;
                if (step.sqrMagnitude <= .000001f) return;
                Vector3 pos = owner.transform.position;
                if (NavMesh.Raycast(pos, pos + step, out var edge, agent.areaMask))
                {
                    Vector3 toEdge = edge.position - pos;
                    Vector3 remaining = step - toEdge;
                    Vector3 normal = new Vector3(edge.normal.x, 0f, edge.normal.z);
                    if (normal.sqrMagnitude > .0001f)
                    {
                        normal.Normalize();
                        Vector3 slide = Vector3.ProjectOnPlane(remaining, normal);
                        Vector3 candidate = toEdge + slide;
                        if (NavMesh.Raycast(pos, pos + candidate, out var secondEdge, agent.areaMask))
                            candidate = secondEdge.position - pos;
                        step = candidate;
                    }
                    else
                    {
                        step = toEdge;
                    }
                }
                if (step.sqrMagnitude > .0000001f)
                    agent.Move(step);
            };

            Transform torch = null;
            if (model.player)
            {
                torch = owner.GetComponentsInChildren<Transform>(true).FirstOrDefault(part => part.name == "Hunter Left Torch");
                var hand = fighter.motion.actor.GetBoneTransform(HumanBodyBones.LeftHand);
                if (torch && hand)
                {
                    torch.SetParent(hand, true);
                    fighter.weapon.BindTorch(torch);
                    // This old fill follows the player at head height, outside the hand torch.
                    var headFill = owner.transform.Find("Lantern near fill");
                    if (headFill) headFill.gameObject.SetActive(false);
                    foreach (var particles in torch.GetComponentsInChildren<ParticleSystem>(true))
                        if (particles.name == "fx_fire")
                        {
                            var settings = particles.main;
                            settings.simulationSpace = ParticleSystemSimulationSpace.Local;
                        }
                }
                foreach (var pose in owner.GetComponentsInChildren<HunterTorchPose>(true)) pose.enabled = false;
                foreach (var ik in owner.GetComponentsInChildren<HunterTorchHandIK>(true)) ik.enabled = false;
                foreach (var bridge in owner.GetComponentsInChildren<HunterGameplayAnimator>(true)) bridge.enabled = false;
            }
            foreach (var renderer in owner.GetComponentsInChildren<Renderer>(true))
                if (!renderer.transform.IsChildOf(actor)) renderer.enabled = false;
            foreach (var animator in owner.GetComponentsInChildren<Animator>(true))
                if (!animator.transform.IsChildOf(actor)) animator.enabled = false;
            return fighter;
        }

        void Update()
        {
            if (!Hunter) return;
            var camera = Arena.ChapterCamera;
            if (Arena.ChapterInputBlocked || !movement.isActiveAndEnabled)
            {
                Hunter.SetGuardHeld(false);
                Hunter.moveInput = Vector3.zero;
                return;
            }
            if (Input.GetKeyDown(KeyCode.T)) Hunter.weapon.ToggleTorch();
            Hunter.moveInput = Quaternion.Euler(0, Arena.CameraYaw, 0) *
                Vector3.ClampMagnitude(new Vector3(Input.GetAxisRaw("Horizontal"), 0, Input.GetAxisRaw("Vertical")), 1);
            Hunter.sprint = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            bool captured = camera.MouseLookActive && movement.WorldPointerAvailable();
            Hunter.SetGuardHeld(captured && Input.GetMouseButton(1));
            if (Input.GetMouseButtonDown(2) && movement.WorldPointerAvailable()) Arena.ToggleTargetLock();
            if (Arena.Locked) Arena.ScrollTargets(Input.mouseScrollDelta.y);
            if (Input.GetKeyDown(KeyCode.Space)) Hunter.Request(CombatCommand.Roll);
            if (movement.WorldPointerAvailable())
            {
                if (Input.GetKeyDown(KeyCode.Q) && !ShouldDeferQToLibraryShelf()) TryUseHolyWater();
                if (Input.GetKeyDown(KeyCode.C)) TryUseSilverDash();
                if (Input.GetKeyDown(KeyCode.K) && HolyWaterUnlocked) TryUseSilverBolt();
            }
            if (!captured) return;
            if (Input.GetMouseButtonDown(0)) Hunter.Request(CombatCommand.Light);
            if (Input.GetKeyDown(KeyCode.R)) Hunter.Request(CombatCommand.Special);
            if (Input.GetKeyDown(KeyCode.F)) Hunter.Request(CombatCommand.Equip);
        }

        public bool ShouldDeferQToLibraryShelf()
        {
            return TryGetComponent(out CourtyardLibraryArrival arrival) && arrival.UsesFormalHallControls &&
                TryGetComponent(out LibraryShelfClicker clicker) && clicker.NearbyShelf() != null &&
                !Arena.HasThreat(8f);
        }

        Vector2 CurrentPointer() => Cursor.lockState == CursorLockMode.Locked
            ? new Vector2(Screen.width * .5f, Screen.height * .5f)
            : (Vector2)Input.mousePosition;

        public bool TryUseHolyWater() => TryAimHolyWater(CurrentPointer());

        public bool TryAimHolyWater(Vector2 screenPosition)
        {
            if (!HolyWaterUnlocked || !Hunter || !Hunter.Alive || !Arena || !Arena.view) return false;
            Vector3 origin = Hunter.transform.position;
            Vector3 forward = Vector3.ProjectOnPlane(Hunter.transform.forward, Vector3.up);
            if (forward.sqrMagnitude < .001f) forward = Vector3.forward;
            forward.Normalize();
            Vector3 candidate = origin + forward * 4.5f;
            int mask = movement.groundMask != 0 ? movement.groundMask.value : ~(1 << 9);
            if (Physics.Raycast(Arena.view.ScreenPointToRay(screenPosition), out var hit, 200f, mask, QueryTriggerInteraction.Ignore))
            {
                Vector3 delta = hit.point - origin;
                Vector3 horiz = new Vector3(delta.x, 0f, delta.z);
                if (horiz.magnitude > 8.0f)
                {
                    horiz = horiz.normalized * 8.0f;
                    candidate = new Vector3(origin.x + horiz.x, hit.point.y, origin.z + horiz.z);
                }
                else candidate = hit.point;
            }
            if (NavMesh.SamplePosition(candidate, out var navHit, 2.5f, NavMesh.AllAreas))
                candidate = navHit.position;
            else if (NavMesh.SamplePosition(origin + forward * 4.5f, out var fallbackHit, 2.5f, NavMesh.AllAreas))
                candidate = fallbackHit.position;
            return TryCastHolyWater(candidate);
        }

        public bool TryCastHolyWater(Vector3 worldPoint)
        {
            if (!HolyWaterUnlocked || !Hunter || !Hunter.Alive) return false;
            return Hunter.TryStartHolyWater(worldPoint);
        }

        public bool TryUseSilverDash() => TryAimSilverDash(CurrentPointer());

        public bool TryAimSilverDash(Vector2 screenPosition)
        {
            if (!SilverDashUnlocked || !Hunter || !Hunter.Alive || !Arena || !Arena.view) return false;
            Ray ray = Arena.view.ScreenPointToRay(screenPosition);
            Vector3 origin = Hunter.transform.position;
            Vector3 dir = Vector3.zero;
            CombatFighter hovered = FindHoveredEnemy(ray);
            if (hovered)
            {
                dir = hovered.transform.position - origin;
                dir.y = 0f;
            }
            else
            {
                int mask = movement.groundMask != 0 ? movement.groundMask.value : ~(1 << 9);
                if (Physics.Raycast(ray, out var hit, 200f, mask, QueryTriggerInteraction.Ignore))
                {
                    dir = hit.point - origin;
                    dir.y = 0f;
                }
            }
            if (dir.sqrMagnitude < .01f)
            {
                dir = Hunter.transform.forward;
                dir.y = 0f;
            }
            return TryCastSilverDash(dir);
        }

        public bool TryCastSilverDash(Vector3 direction)
        {
            if (!SilverDashUnlocked || !Hunter || !Hunter.Alive) return false;
            return Hunter.TryStartSilverDash(direction);
        }

        CombatFighter FindHoveredEnemy(Ray ray)
        {
            RaycastHit hit;
            if (!Physics.Raycast(ray, out hit, 200f, 1 << 9, QueryTriggerInteraction.Ignore) &&
                !Physics.SphereCast(ray, .35f, out hit, 200f, 1 << 9, QueryTriggerInteraction.Ignore))
                return null;
            var fighter = hit.collider.GetComponentInParent<CombatFighter>();
            if (!fighter || fighter == Hunter || fighter.player || !fighter.Alive ||
                (Arena.InChapter && !fighter.ChapterReady)) return null;
            if (Physics.Linecast(ray.origin, hit.point, ~(1 << 9), QueryTriggerInteraction.Ignore)) return null;
            return fighter;
        }

        void OnHolyWaterReleased(Vector3 point)
        {
            if (TryGetComponent(out CourtyardChapter courtyard))
                courtyard.MarkHolyWaterPracticed();
            if (TryGetComponent(out CourtyardEffects effects))
                effects.HolyImpact(point);
            else
            {
                if (!holyTone) holyTone = DemoAudioSynth.Create("FormalHolyWater", .65f, 340f, .22f, false);
                AudioSource.PlayClipAtPoint(holyTone, point, .55f);
            }
            StartCoroutine(SpawnHolyWaterAura(point));
        }

        void OnSilverDashStarted(Vector3 origin)
        {
            if (!dashTone) dashTone = DemoAudioSynth.Create("SilverDash", .24f, 520f, .35f, false);
            AudioSource.PlayClipAtPoint(dashTone, origin, .45f);
            StartCoroutine(SpawnSilverDashTrail());
        }

        void OnSilverDashHit(Vector3 point) => SpawnSparkBurst(point, new Color(.86f, .93f, 1f), 26, .48f);

        Material EnsureVfxMaterial()
        {
            if (vfxMaterial) return vfxMaterial;
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (!shader) shader = Shader.Find("Particles/Standard Unlit");
            if (!shader) shader = Shader.Find("Universal Render Pipeline/Unlit");
            vfxMaterial = new Material(shader);
            if (vfxMaterial.HasProperty("_Surface")) vfxMaterial.SetFloat("_Surface", 1f);
            if (vfxMaterial.HasProperty("_Blend")) vfxMaterial.SetFloat("_Blend", 0f);
            vfxMaterial.renderQueue = 3000;
            return vfxMaterial;
        }

        IEnumerator SpawnHolyWaterAura(Vector3 point)
        {
            var root = new GameObject("Holy Water Aura");
            root.transform.SetPositionAndRotation(point + Vector3.up * .06f, Quaternion.Euler(90f, 0f, 0f));
            var line = root.AddComponent<LineRenderer>();
            line.useWorldSpace = false;
            line.alignment = LineAlignment.TransformZ;
            line.loop = true;
            line.positionCount = 48;
            line.startWidth = .11f;
            line.endWidth = .11f;
            var mat = new Material(EnsureVfxMaterial());
            line.material = mat;
            var lightObj = new GameObject("Holy Aura Light");
            lightObj.transform.SetParent(root.transform, false);
            lightObj.transform.localPosition = new Vector3(0f, 0f, -.6f);
            var glow = lightObj.AddComponent<Light>();
            glow.type = LightType.Point;
            glow.color = new Color(1f, .86f, .48f);
            glow.range = CombatFighter.HolyWaterRadius * 2f;
            glow.shadows = LightShadows.None;
            SpawnSparkBurst(point + Vector3.up * .12f, new Color(1f, .86f, .44f), 36, .75f);

            const float duration = 1.2f;
            for (float elapsed = 0f; elapsed < duration; elapsed += Time.deltaTime)
            {
                float t = elapsed / duration;
                float radius = CombatFighter.HolyWaterRadius * Mathf.Lerp(.35f, 1f, Mathf.SmoothStep(0f, 1f, Mathf.Min(1f, t * 4f)));
                for (int i = 0; i < 48; i++)
                {
                    float angle = i * Mathf.PI * 2f / 48f;
                    line.SetPosition(i, new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius, 0f));
                }
                float alpha = (1f - Mathf.SmoothStep(.2f, 1f, t)) * .85f;
                Color col = new Color(1f, .86f, .46f, alpha);
                line.startColor = line.endColor = col;
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", col);
                else mat.color = col;
                glow.intensity = 3.0f * alpha;
                yield return null;
            }
            Destroy(mat);
            Destroy(root);
        }

        IEnumerator SpawnSilverDashTrail()
        {
            if (!Hunter) yield break;
            var trailObj = new GameObject("Silver Dash Trail");
            trailObj.transform.SetParent(Hunter.transform, false);
            trailObj.transform.localPosition = Vector3.up * .95f;
            var trail = trailObj.AddComponent<TrailRenderer>();
            trail.time = .24f;
            trail.startWidth = .24f;
            trail.endWidth = .02f;
            var mat = new Material(EnsureVfxMaterial());
            Color tint = new Color(.84f, .92f, 1f, .55f);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", tint);
            else mat.color = tint;
            trail.material = mat;
            trail.startColor = new Color(.92f, .96f, 1f, .65f);
            trail.endColor = new Color(.65f, .78f, .95f, 0f);
            yield return new WaitForSeconds(CombatFighter.SilverDashDuration + .05f);
            if (trailObj) trailObj.transform.SetParent(null, true);
            yield return new WaitForSeconds(.28f);
            Destroy(mat);
            if (trailObj) Destroy(trailObj);
        }

        void SpawnSparkBurst(Vector3 point, Color color, int count, float lifetime)
        {
            var fx = new GameObject("Formal Skill Sparks");
            fx.transform.position = point;
            var particles = fx.AddComponent<ParticleSystem>();
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = particles.main;
            main.loop = false;
            main.startColor = color;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime * .45f, lifetime);
            main.startSize = new ParticleSystem.MinMaxCurve(.04f, .11f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.4f, 4.6f);
            main.gravityModifier = .65f;
            var emission = particles.emission;
            emission.enabled = false;
            var shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Hemisphere;
            shape.radius = .22f;
            fx.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
            if (!particleMaterial)
            {
                var shader = Resources.Load<Shader>("RavineParticles");
                if (!shader) shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
                if (!shader) shader = Shader.Find("Particles/Standard Unlit");
                if (shader) particleMaterial = new Material(shader);
            }
            if (particleMaterial) particles.GetComponent<ParticleSystemRenderer>().sharedMaterial = particleMaterial;
            particles.Play();
            particles.Emit(count);
            Destroy(fx, lifetime + .25f);
        }

        void TryUseSilverBolt()
        {
            if (!Hunter || !Hunter.Alive || Time.time < silverBoltReadyAt) return;
            if (Hunter.State != CombatState.Free && Hunter.State != CombatState.Recovery) return;
            silverBoltReadyAt = Time.time + HunterRules.SilverBoltCooldown;
            Vector3 origin = Hunter.transform.position + Vector3.up * 1.25f;
            CombatFighter target = Arena && Arena.Locked && Arena.Locked.Alive ? Arena.Locked : null;
            Vector3 dir = target
                ? Vector3.ProjectOnPlane(target.transform.position - Hunter.transform.position, Vector3.up).normalized
                : Quaternion.Euler(0, Arena ? Arena.CameraYaw : Hunter.transform.eulerAngles.y, 0) * Vector3.forward;
            if (dir.sqrMagnitude < 0.01f) dir = Hunter.transform.forward;
            Vector3 hitPoint = origin + dir * 14f;
            CombatFighter hitEnemy = null;
            if (Arena && Arena.enemies != null)
            {
                float bestDist = 14f;
                foreach (var enemy in Arena.enemies)
                {
                    if (!enemy || !enemy.Alive || !enemy.gameObject.activeInHierarchy) continue;
                    Vector3 toEnemy = Vector3.ProjectOnPlane(enemy.transform.position - Hunter.transform.position, Vector3.up);
                    float d = toEnemy.magnitude;
                    if (d > bestDist || d < 0.1f) continue;
                    if (Vector3.Angle(dir, toEnemy) <= 14f)
                    {
                        bestDist = d;
                        hitEnemy = enemy;
                        hitPoint = enemy.transform.position + Vector3.up * 1.1f;
                    }
                }
            }
            if (hitEnemy) hitEnemy.Receive(Hunter, HunterRules.SilverBoltDamage, false, false);
            var beam = new GameObject("Silver Bolt Tracer");
            var line = beam.AddComponent<LineRenderer>();
            line.positionCount = 2;
            line.SetPosition(0, origin + dir * 0.45f);
            line.SetPosition(1, hitPoint);
            line.startWidth = 0.045f;
            line.endWidth = 0.015f;
            line.startColor = new Color(0.85f, 0.94f, 1f, 0.95f);
            line.endColor = new Color(0.55f, 0.80f, 1f, 0.25f);
            if (!vfxMaterial) vfxMaterial = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            line.sharedMaterial = vfxMaterial;
            Destroy(beam, 0.16f);
        }

        public void RestoreHealth(int hp, bool restart)
        {
            if (!Hunter) return;
            if (restart)
            {
                Hunter.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
                Hunter.ResetChapterActor(hp);
            }
            else Hunter.health = hp;
        }

        void OnDestroy()
        {
            if (holyTone) Destroy(holyTone);
            if (dashTone) Destroy(dashTone);
            if (vfxMaterial) Destroy(vfxMaterial);
            if (particleMaterial) Destroy(particleMaterial);
            if (Arena) Destroy(Arena.gameObject);
        }
    }
}
