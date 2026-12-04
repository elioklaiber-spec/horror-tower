using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace HorrorTower
{
    /// <summary>
    /// Joueur à la première personne : déplacement, lampe de poche capricieuse, pistolet,
    /// changement d'objet à la molette et « concentration » (ralenti) au clic droit.
    /// </summary>
    public class PlayerController : MonoBehaviour
    {
        public const float EyeH = 1.65f;
        public const float FocusMax = 10f;       // secondes de ralenti disponibles
        public const float FocusRecharge = 20f;  // secondes pour une recharge complète
        const float FocusTimeScale = 0.3f;

        public Camera cam;
        public int item;                 // 0 = lampe, 1 = pistolet
        public int mag = 8, spare = 24;
        public const int MagSize = 8;
        public float stamina = 1f;
        public const float MaxHp = 100f;
        public float hp = MaxHp;
        public float hurtT;   // effet rouge après une blessure

        /// <summary>Un monstre (ou autre) blesse le joueur. Renvoie vrai si c'est mortel.</summary>
        public bool Damage(float amount, Vector3 from)
        {
            if (hp <= 0f) return false;
            hp = Mathf.Max(0f, hp - amount);
            hurtT = 1f;
            Shake(Mathf.Clamp(amount / 40f, 0.3f, 1f));
            PlayOneShot(HorrorGame.I.sStep, 1f, 0.5f);
            // le coup repousse un peu
            var push = transform.position - from; push.y = 0;
            if (push.sqrMagnitude > 0.01f && cc.enabled) cc.Move(push.normalized * 0.8f);
            return hp <= 0f;
        }

        public void Heal(float amount) { hp = Mathf.Min(MaxHp, hp + amount); }
        public bool frozen, reloading;
        public float focus = FocusMax;   // jauge de ralenti
        public bool focusLocked;         // vidée : bloquée jusqu'à recharge complète
        public bool focusing;

        CharacterController cc;
        Transform camT, hand, lampModel, gunModel, lightPivot;
        Light spot, gunLight, muzzle;
        GameObject lampCone, gunCone;
        /// <summary>Une lumière portée est allumée (lampe ou lampe du pistolet) : le joueur est plus visible.</summary>
        public bool AnyLightOn => LampOn || (item == 1 && switchT < 0);
        Renderer lens;
        Mats mats;
        AudioSource sfx, amb, heart;
        float yaw, pitch, vy, bob, stepAcc, shake, recoil, fireCd, muzzleT, switchT = -1f, kick, focusBlend;
        bool exhausted;
        Vector3 handBase = new Vector3(0.2f, -0.2f, 0.4f);
        Quaternion lookOverride; bool hasLookOverride;

        enum Lamp { On, Flicker, Off }
        Lamp lamp = Lamp.On;
        float lampTimer, stateT, flickT;
        bool lampLit = true;

        /// <summary>La lampe est en panne (coupure) : noir complet, plus d'interface.</summary>
        public bool InBlackout => item == 0 && switchT < 0 && (lamp == Lamp.Off || (lamp == Lamp.Flicker && !lampLit));
        public bool LampOn => item == 0 && lampLit && switchT < 0 && blackoutT <= 0f;
        float blackoutT;
        /// <summary>Coupe brièvement toutes les lumières portées (screamer).</summary>
        public void Blackout(float t) => blackoutT = t;
        public Vector3 EyePos => camT.position;
        public float Pitch => pitch;
        public float MoveSpeed => cc != null && cc.enabled ? new Vector3(cc.velocity.x, 0, cc.velocity.z).magnitude : 0f;

        public void Init(Mats m)
        {
            mats = m;
            cc = gameObject.AddComponent<CharacterController>();
            cc.height = 1.8f; cc.radius = 0.35f; cc.center = new Vector3(0, 0.9f, 0);
            cc.stepOffset = 0.45f; cc.slopeLimit = 50f; cc.skinWidth = 0.03f;
            yaw = transform.eulerAngles.y;

            var camGo = new GameObject("Camera") { tag = "MainCamera" };
            camT = camGo.transform;
            camT.SetParent(transform, false);
            camT.localPosition = new Vector3(0, EyeH, 0);
            cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            cam.nearClipPlane = 0.03f; cam.farClipPlane = 150f; cam.fieldOfView = 70f;
            var ud = cam.GetUniversalAdditionalCameraData();
            ud.renderPostProcessing = true;
            ud.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            camGo.AddComponent<AudioListener>();

            var g = HorrorGame.I;
            sfx = camGo.AddComponent<AudioSource>(); sfx.spatialBlend = 0;
            amb = camGo.AddComponent<AudioSource>(); amb.clip = g.sDrone; amb.loop = true; amb.volume = 0.35f; amb.Play();
            heart = camGo.AddComponent<AudioSource>(); heart.clip = g.sHeart; heart.loop = true; heart.volume = 0f; heart.Play();
            camGo.AddComponent<AmbientSounds>().Init(camT);

            // Lampe : lumière attachée à la caméra avec un léger retard (balancement réaliste)
            lightPivot = Parts.Pivot(camT, new Vector3(0.12f, -0.12f, 0.1f), "FaisceauLampe");
            spot = Beam.Create(lightPivot, 50f, 60f, 360f, new Color(1f, 0.93f, 0.8f), out lampCone);

            // halo doux autour du joueur : on distingue ce qui est proche, même hors du faisceau
            var aura = Parts.Pivot(camT, new Vector3(0, 0.2f, 0), "Halo").gameObject.AddComponent<Light>();
            aura.type = LightType.Point; aura.range = 18f; aura.intensity = 12f;
            aura.color = new Color(0.85f, 0.88f, 0.95f); aura.shadows = LightShadows.None;

            hand = Parts.Pivot(camT, handBase, "Main");
            BuildLamp();
            BuildGun();
            // Lampe tactique sous le canon du pistolet
            var gl = Parts.Pivot(gunModel, new Vector3(0, -0.018f, 0.16f), "LampeTactique");
            Parts.Part(PrimitiveType.Cylinder, gl, new Vector3(0, 0, -0.04f), new Vector3(0.022f, 0.035f, 0.022f), new Vector3(90, 0, 0), mats.black, false);
            gunLight = Beam.Create(Parts.Pivot(camT, new Vector3(0.05f, -0.12f, 0.1f), "FaisceauPistolet"), 32f, 50f, 220f, new Color(0.92f, 0.95f, 1f), out gunCone);

            lampTimer = Random.Range(20f, 45f);
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        Renderer[] sleeves;
        public void SetSkin(int skin)
        {
            if (sleeves == null)
            {
                sleeves = new Renderer[2];
                sleeves[0] = Parts.Part(PrimitiveType.Capsule, lampModel, new Vector3(0.01f, -0.03f, -0.2f), new Vector3(0.075f, 0.16f, 0.075f), new Vector3(80, 0, 0), mats.black, false).GetComponent<Renderer>();
                sleeves[1] = Parts.Part(PrimitiveType.Capsule, gunModel, new Vector3(0.01f, -0.07f, -0.22f), new Vector3(0.075f, 0.16f, 0.075f), new Vector3(70, 0, 0), mats.black, false).GetComponent<Renderer>();
            }
            foreach (var s in sleeves) s.sharedMaterial = Skins.TorsoMat(skin);
        }

        void BuildLamp()
        {
            lampModel = Parts.Pivot(hand, Vector3.zero, "Lampe");
            Parts.Part(PrimitiveType.Cylinder, lampModel, new Vector3(0, 0, 0), new Vector3(0.04f, 0.09f, 0.04f), new Vector3(90, 0, 0), mats.metal, false);
            Parts.Part(PrimitiveType.Cylinder, lampModel, new Vector3(0, 0, 0.11f), new Vector3(0.058f, 0.025f, 0.058f), new Vector3(90, 0, 0), mats.metal, false);
            lens = Parts.Part(PrimitiveType.Cylinder, lampModel, new Vector3(0, 0, 0.137f), new Vector3(0.05f, 0.003f, 0.05f), new Vector3(90, 0, 0), mats.lensOn, false).GetComponent<Renderer>();
            Parts.Part(PrimitiveType.Cube, lampModel, new Vector3(0, 0.022f, 0.02f), new Vector3(0.012f, 0.008f, 0.03f), Vector3.zero, mats.black, false);
        }

        void BuildGun()
        {
            gunModel = Parts.Pivot(hand, new Vector3(-0.02f, 0, 0), "Pistolet");
            Parts.Part(PrimitiveType.Cube, gunModel, new Vector3(0, 0.03f, 0.05f), new Vector3(0.035f, 0.045f, 0.21f), Vector3.zero, mats.metal, false);
            Parts.Part(PrimitiveType.Cube, gunModel, new Vector3(0, 0.0f, 0.04f), new Vector3(0.032f, 0.02f, 0.17f), Vector3.zero, mats.black, false);
            Parts.Part(PrimitiveType.Cube, gunModel, new Vector3(0, -0.055f, -0.03f), new Vector3(0.03f, 0.11f, 0.05f), new Vector3(-15, 0, 0), mats.black, false);
            Parts.Part(PrimitiveType.Cube, gunModel, new Vector3(0, -0.02f, 0.01f), new Vector3(0.008f, 0.03f, 0.04f), Vector3.zero, mats.black, false); // pontet
            // viseurs tritium (visibles dans le noir)
            Parts.Part(PrimitiveType.Cube, gunModel, new Vector3(0, 0.057f, 0.145f), new Vector3(0.006f, 0.006f, 0.006f), Vector3.zero, mats.greenDot, false);
            Parts.Part(PrimitiveType.Cube, gunModel, new Vector3(-0.01f, 0.057f, -0.045f), new Vector3(0.005f, 0.005f, 0.005f), Vector3.zero, mats.greenDot, false);
            Parts.Part(PrimitiveType.Cube, gunModel, new Vector3(0.01f, 0.057f, -0.045f), new Vector3(0.005f, 0.005f, 0.005f), Vector3.zero, mats.greenDot, false);
            var mz = Parts.Pivot(gunModel, new Vector3(0, 0.03f, 0.2f), "Bouche");
            muzzle = mz.gameObject.AddComponent<Light>();
            muzzle.type = LightType.Point; muzzle.range = 16f; muzzle.intensity = 25f;
            muzzle.color = new Color(1f, 0.72f, 0.35f); muzzle.shadows = LightShadows.Hard; muzzle.enabled = false;
            gunModel.gameObject.SetActive(false);
        }

        public void Warp(Vector3 pos, float newYaw) { cc.enabled = false; transform.position = pos; yaw = newYaw; cc.enabled = true; }

        public void Shake(float a) => shake = Mathf.Max(shake, a);
        public void PlayClick() => sfx.PlayOneShot(HorrorGame.I.sClick, 0.8f);
        public void PlayOneShot(AudioClip c, float v, float pitch = 1f) { sfx.pitch = pitch; sfx.PlayOneShot(c, v); }

        public void LookAtPoint(Vector3 p)
        {
            lookOverride = Quaternion.LookRotation(p - camT.position);
            hasLookOverride = true;
        }

        public void Freeze()
        {
            frozen = true;
            cc.enabled = false;
            StopFocus();
        }

        void Update()
        {
            var g = HorrorGame.I;
            if (g.InMenu) return;
            blackoutT -= Time.unscaledDeltaTime;
            var kb = Keyboard.current; var mouse = Mouse.current;
            float dt = Time.deltaTime;

            // Tremblement / recul
            shake = Mathf.MoveTowards(shake, 0, Time.unscaledDeltaTime * 1.5f);
            hurtT = Mathf.MoveTowards(hurtT, 0, Time.unscaledDeltaTime * 1.2f);
            recoil = Mathf.Lerp(recoil, 0, dt * 10f);
            kick = Mathf.Lerp(kick, 0, dt * 14f);

            if (frozen)
            {
                if (hasLookOverride) camT.rotation = Quaternion.Slerp(camT.rotation, lookOverride, Time.unscaledDeltaTime * 12f);
                camT.localPosition = new Vector3(0, EyeH, 0) + Random.insideUnitSphere * shake * 0.08f;
                heart.volume = Mathf.MoveTowards(heart.volume, 0, Time.unscaledDeltaTime);
                UpdateLights();
                return;
            }

            if (mouse != null && mouse.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked)
            { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }

            // --- Regard ---
            if (mouse != null && Cursor.lockState == CursorLockMode.Locked)
            {
                float sens = (focusing ? 0.05f : 0.09f) * HorrorGame.Sensitivity; // plus précis pendant le ralenti
                var md = mouse.delta.ReadValue() * sens;
                yaw += md.x;
                pitch = Mathf.Clamp(pitch - md.y, -85f, 85f);
            }
            transform.rotation = Quaternion.Euler(0, yaw, 0);
            var shakeRot = Quaternion.Euler(Random.insideUnitSphere * shake * 4f);
            camT.localRotation = Quaternion.Euler(pitch - recoil, 0, 0) * shakeRot;

            // --- Déplacement ---
            Vector2 mv = Vector2.zero;
            if (kb != null)
            {
                if (kb.wKey.isPressed || kb.zKey.isPressed) mv.y += 1;
                if (kb.sKey.isPressed) mv.y -= 1;
                if (kb.dKey.isPressed) mv.x += 1;
                if (kb.aKey.isPressed || kb.qKey.isPressed) mv.x -= 1;
            }
            mv = Vector2.ClampMagnitude(mv, 1f);
            bool moving = mv.sqrMagnitude > 0.01f;
            bool wantRun = kb != null && kb.leftShiftKey.isPressed && moving && mv.y > 0;
            if (stamina <= 0f) exhausted = true;
            if (exhausted && stamina > 0.35f) exhausted = false;
            bool running = wantRun && !exhausted;
            stamina = Mathf.Clamp01(stamina + (running ? -0.22f : 0.12f) * dt);
            float speed = running ? 6f : 3.2f;

            var move = transform.TransformDirection(new Vector3(mv.x, 0, mv.y)) * speed;
            if (cc.isGrounded && vy < 0) vy = -2f;
            vy -= 20f * dt;
            cc.Move((move + Vector3.up * vy) * dt);

            // Balancement de tête et bruits de pas
            float hs = new Vector3(cc.velocity.x, 0, cc.velocity.z).magnitude;
            bob += dt * hs * 1.9f;
            camT.localPosition = new Vector3(Mathf.Cos(bob * 0.5f) * 0.03f * Mathf.Min(hs, 1f), EyeH + Mathf.Sin(bob) * 0.045f * Mathf.Min(hs / 3f, 1.3f), 0)
                                 + Random.insideUnitSphere * shake * 0.05f;
            if (cc.isGrounded)
            {
                stepAcc += hs * dt;
                if (stepAcc > (running ? 2.6f : 2.0f))
                {
                    stepAcc = 0;
                    sfx.pitch = Random.Range(0.85f, 1.15f);
                    sfx.PlayOneShot(g.sStep, running ? 0.55f : 0.3f);
                    sfx.pitch = 1f;
                    if (running) g.Noise(transform.position, 12f);
                }
            }

            // --- Objets ---
            if (mouse != null && switchT < 0 && !reloading && Mathf.Abs(mouse.scroll.ReadValue().y) > 0.01f)
                switchT = 0f;
            if (switchT >= 0)
            {
                float prev = switchT;
                switchT += dt;
                if (prev < 0.25f && switchT >= 0.25f)
                {
                    item = 1 - item;
                    lampModel.gameObject.SetActive(item == 0);
                    gunModel.gameObject.SetActive(item == 1);
                    PlayClick();
                }
                if (switchT >= 0.5f) switchT = -1f;
            }
            float lower = switchT >= 0 ? Mathf.Sin(Mathf.PI * switchT / 0.5f) * 0.35f : 0f;
            if (reloading) lower = Mathf.Max(lower, 0.12f);
            hand.localPosition = handBase + new Vector3(Mathf.Cos(bob * 0.5f) * 0.012f, -lower + Mathf.Sin(bob) * 0.01f, -kick * 0.08f);
            hand.localRotation = Quaternion.Euler(-kick * 18f, 0, 0);

            UpdateFocus(mouse);

            if (item == 1 && switchT < 0 && !reloading)
            {
                fireCd -= dt;
                if (mouse != null && mouse.leftButton.wasPressedThisFrame && Cursor.lockState == CursorLockMode.Locked && fireCd <= 0)
                {
                    if (mag > 0) Shoot(); else { PlayClick(); fireCd = 0.25f; }
                }
                if (kb != null && kb.rKey.wasPressedThisFrame && mag < MagSize && spare > 0) StartCoroutine(Reload());
            }

            UpdateLamp(dt);
            UpdateLights();

            // Cœur qui bat quand un monstre chasse
            float target = g.AnyChasing ? 0.8f : 0f;
            heart.volume = Mathf.MoveTowards(heart.volume, target, dt * 0.6f);
            heart.pitch = g.AnyChasing ? 1.35f : 1f;

            // Sécurité : chute hors carte
            if (transform.position.y < -10f) { cc.enabled = false; transform.position = Tower.CellCenter(0, g.tower.spawn) + Vector3.up * 0.2f; cc.enabled = true; }
        }

        // ---------- Ralenti de visée (clic droit) ----------
        void UpdateFocus(Mouse mouse)
        {
            float udt = Time.unscaledDeltaTime;
            bool held = mouse != null && mouse.rightButton.isPressed && Cursor.lockState == CursorLockMode.Locked;
            bool can = !focusLocked && focus > 0f && item == 1 && switchT < 0;

            if (held && can)
            {
                if (!focusing) { focusing = true; PlayOneShot(HorrorGame.I.sClick, 0.5f, 0.5f); }
                focus = Mathf.Max(0f, focus - udt);
                if (focus <= 0f)
                {
                    focusLocked = true;
                    HorrorGame.I.Show("Concentration épuisée — recharge…", 2f);
                    StopFocus();
                }
            }
            else
            {
                if (focusing) StopFocus();
                focus = Mathf.Min(FocusMax, focus + udt * FocusMax / FocusRecharge);
                if (focusLocked && focus >= FocusMax) { focusLocked = false; HorrorGame.I.Show("Concentration prête", 1.5f); }
            }

            focusBlend = Mathf.MoveTowards(focusBlend, focusing ? 1f : 0f, udt * 5f);
            // en ligne on ne peut pas ralentir le temps des autres : seule la visée devient plus précise
            Time.timeScale = HorrorGame.I.Online ? 1f : Mathf.Lerp(1f, FocusTimeScale, focusBlend);
            Time.fixedDeltaTime = 0.02f * Time.timeScale;
            cam.fieldOfView = Mathf.Lerp(70f, 42f, focusBlend);
            HorrorGame.I.SetFocusFX(focusBlend);
            // Viseur au centre de l'écran pendant la visée
            handBase = Vector3.Lerp(new Vector3(0.2f, -0.2f, 0.4f), new Vector3(0.02f, -0.085f, 0.33f), focusBlend);
        }

        public void StopFocus()
        {
            focusing = false;
            Time.timeScale = 1f;
            Time.fixedDeltaTime = 0.02f;
        }

        void Shoot()
        {
            var g = HorrorGame.I;
            mag--;
            fireCd = 0.22f;
            muzzleT = 0.05f;
            recoil += focusing ? 1.2f : 3f;
            kick = 1f;
            Shake(0.12f);
            sfx.pitch = Random.Range(0.95f, 1.05f) * Mathf.Lerp(1f, 0.6f, focusBlend);
            sfx.PlayOneShot(g.sGun, 0.9f);
            sfx.pitch = 1f;
            var ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0));
            if (Physics.Raycast(ray, out var hit, 90f, Physics.AllLayers, QueryTriggerInteraction.Ignore))
            {
                var mo = hit.collider.GetComponentInParent<Monster>();
                if (mo != null)
                {
                    bool headshot = hit.collider.name == "TeteHitbox";
                    int dmg = headshot ? 50 : 25; // le double dans la tête
                    if (mo.Alive) g.ShowDamage(hit.point, dmg, headshot);
                    mo.Hit(dmg);
                }
                else BulletHole(hit);
            }
            g.Noise(transform.position, 45f);
        }

        void BulletHole(RaycastHit hit)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(q.GetComponent<Collider>());
            q.transform.position = hit.point + hit.normal * 0.005f;
            q.transform.rotation = Quaternion.LookRotation(-hit.normal);
            q.transform.localScale = Vector3.one * 0.06f;
            q.GetComponent<Renderer>().sharedMaterial = mats.black;
            q.transform.SetParent(HorrorGame.I.LevelRoot, true);
            Destroy(q, 60f);
        }

        IEnumerator Reload()
        {
            reloading = true;
            PlayClick();
            yield return new WaitForSeconds(0.7f);
            PlayClick();
            yield return new WaitForSeconds(0.7f);
            int n = Mathf.Min(MagSize - mag, spare);
            mag += n; spare -= n;
            PlayOneShot(HorrorGame.I.sClick, 1f, 0.7f);
            reloading = false;
        }

        // ---------- Lampe capricieuse ----------
        void UpdateLamp(float dt)
        {
            if (item != 0 || switchT >= 0) return;
            switch (lamp)
            {
                case Lamp.On:
                    lampLit = true;
                    lampTimer -= dt;
                    if (lampTimer <= 0)
                    {
                        lamp = Lamp.Flicker;
                        stateT = Random.Range(1.5f, 3f);
                        sfx.PlayOneShot(HorrorGame.I.sBuzz, 0.6f);
                    }
                    break;
                case Lamp.Flicker:
                    stateT -= dt; flickT -= dt;
                    if (flickT <= 0) { lampLit = !lampLit; flickT = Random.Range(0.03f, 0.18f); }
                    if (stateT <= 0) { lamp = Lamp.Off; lampLit = false; stateT = Random.Range(2f, 4.5f); }
                    break;
                case Lamp.Off:
                    lampLit = false;
                    stateT -= dt;
                    if (stateT <= 0)
                    {
                        lamp = Lamp.On; lampLit = true;
                        lampTimer = Random.Range(25f, 70f);
                        // pas de screamer à chaque fois : parfois la lampe revient… et il n'y a rien,
                        // parfois on n'est plus au même endroit de l'étage
                        float roll = Random.value;
                        if (roll < 0.35f) HorrorGame.I.Screamer();
                        else if (roll < 0.55f) TeleportOnFloor();
                    }
                    break;
            }
        }

        /// <summary>Dans le noir, le joueur se retrouve ailleurs sur le même étage.</summary>
        void TeleportOnFloor()
        {
            var g = HorrorGame.I;
            int f = Tower.FloorOf(transform.position.y);
            if (f >= Tower.Floors) return; // pas sur le toit
            var here = Tower.CellOf(transform.position);
            Vector2Int c; int guard = 0;
            do c = new Vector2Int(Random.Range(0, Tower.N), Random.Range(0, Tower.N));
            while ((g.tower.IsStairCell(f, c) || Tower.Manhattan(c, here) < 3) && ++guard < 100);
            cc.enabled = false;
            transform.position = Tower.CellCenter(f, c) + Vector3.up * 0.1f;
            yaw = Random.Range(0, 4) * 90f;
            cc.enabled = true;
            Shake(0.6f);
            PlayOneShot(g.sBuzz, 0.8f, 0.5f);
            g.Show("…où suis-je ?", 3f);
        }

        void UpdateLights()
        {
            bool on = LampOn && !(HorrorGame.I.state == GameState.Dead);
            spot.enabled = on; lampCone.SetActive(false);
            lens.sharedMaterial = on ? mats.lensOn : mats.lensOff;
            bool gOn = item == 1 && blackoutT <= 0f && HorrorGame.I.state != GameState.Dead;
            gunLight.enabled = gOn; gunCone.SetActive(false);
            // retard de la lampe sur le regard
            lightPivot.rotation = camT.rotation; // lumière solidaire du regard : plus d'effet de balayage en marchant
            muzzleT -= Time.deltaTime;
            muzzle.enabled = muzzleT > 0;
            if (muzzle.enabled) muzzle.intensity = Random.Range(15f, 30f);
        }

        void OnDestroy()
        {
            Time.timeScale = 1f;
            Time.fixedDeltaTime = 0.02f;
        }
    }
}
