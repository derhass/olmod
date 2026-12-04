using HarmonyLib;
using Overload;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace GameMod
{
    class MPInstareap
    {
        public static bool mms_instareap { get; set; }

        public static bool mms_instareap_rapid_fire { get; set; }

        public static string GetMMSInstareap()
        {
            return MenuManager.GetToggleSetting(Convert.ToInt32(mms_instareap));
        }

        public static string GetMMSInstareapRapidFire()
        {
            return MenuManager.GetToggleSetting(Convert.ToInt32(mms_instareap_rapid_fire));
        }

        // Ships[].static_wb[6].gp_fire_wait is 1.5 s on the Pyro-GL and Phoenix, 1.2 on the Magnum
        private const float MD_COOLDOWN_TIME = 1.5f;
        // The rapid fire setting copies a Descent 3 instareap bug that drops the cooldown. Fire on
        // release still needs a press and a release, so this only caps a flood the server must drop.
        private const float MD_RAPID_FIRE_COOLDOWN_TIME = 0.1f;
        private const float MD_TIME_TILL_ZOOM_KICKS_IN = 0.5f;  // seconds after the press, not at it
        // metres. D3 caps the slug by lifetime instead - 0.15 s at 15000 u/s, far enough that
        // no indoor level reaches the end of it.
        private const float MD_RANGE = 100f;

        // A D3 unit is not an Overload metre, and no single factor converts both lengths and
        // speeds: D3 flies 1.38x faster relative to its own ship, so the two anchors differ by
        // 1.81x (mdhall-port/doc/SCALE.md). Each constant below takes the anchor for whatever
        // it is judged against in play -
        //
        //   beam thickness, ring size   the ship you see beside it, Pyro visible half-width
        //   hit radius                  the radius D3 adds it to, Pyro collision size
        //   knockback, recoil           each game's own trichord speed
        //
        // - and angles and times need no conversion, being degrees and seconds in both.
        private const float D3_SHIP_HALF_WIDTH = 4.563f;
        private const float D3_SHIP_COLLISION_RADIUS = 6.67608f;
        private const float OVERLOAD_SHIP_RADIUS = 1.2f;
        private const float D3_UNIT = OVERLOAD_SHIP_RADIUS / D3_SHIP_HALF_WIDTH;

        // Speeds convert by the distance they move you rather than by their magnitude: a D3
        // impulse decays with tau = mass/drag and so travels dv*tau, and Overload's drag of 2.5
        // gives tau 0.4 s against the Phoenix's 0.3. With the trichord factor
        // 16.87 / (67 * sqrt 3) = 0.14537 that makes v_overload = dv * 0.3 * 0.14537 / 0.4.
        // Every D3 figure below is the Phoenix's.

        // bump_two_objects (collide.cpp:1707) on a 0.8-mass slug at a fixed 15000 u/s,
        // restitution 0.1: 1.1 * 15000 / (1/24 + 1/0.8) / 24 = 532.3 u/s, plus the 0.02 s
        // shockwave the impact spawns, impact_force 2500 / 24 = 104.2 u/s at distance zero,
        // which a direct victim always takes in full. Matching the speed rather than the
        // distance would give 92.5 m/s - a third further thrown, Overload holding a kick longer.
        private const float MD_KNOCKBACK_SPEED = 69.4f;

        // recoil_force 1500 / mass 24 = 62.5 u/s, the formula D3 applies to its robots
        // (robotfire.cpp:158). Its player fire path never uses it - WBFireBattery touches no
        // velocity at all - so this one is ours, not Descent 3's.
        private const float MD_RECOIL_SPEED = 6.8f;

        // WeaponFire.cpp:2910 adds ship_mass * 2 when a zoom weapon fires, and ShakePlayer
        // (damage.cpp:1436) spends it as a fresh random angle on pitch, yaw AND roll every
        // rendered frame, bleeding off linearly at MAX_SHAKE_MAGNITUDE/3 per second. Each axis
        // takes (rand()%5 - 2) * magnitude D3 angle units, so +-0.53 degrees at the Phoenix's
        // 48, which is spent after 1.2 s.
        private const float MD_SHAKE_MAGNITUDE = 24f * 2f;
        private const float MD_SHAKE_DECAY = 120f / 3f;
        private const float D3_ANGLE_TO_DEGREES = 360f / 65536f;

        // Weapons[].size, the radius of the swept sphere D3 moves the slug with. What decides
        // whether a shot connects is that radius against the one D3 adds it to - still_size +
        // rad on the target's full size, players being excluded from the anim_size branch
        // (findintersection.cpp:1760/1792) - which is why this takes the collision anchor and
        // the beam above does not. The slug is 0.337 ship radii, the pair reach 1.337, in
        // either game. PF_POINT_COLLIDE_WALLS then drops the radius to zero against level
        // geometry alone (findintersection.cpp:2694): forgiving against ships, still unable to
        // clip a corner you shot past.
        // 0.3: the converted figure let grazes land that nobody reads as a hit, playtested 2026-10-26
        private const float MD_HIT_RADIUS = 0.3f * 2.2503459f * (OVERLOAD_SHIP_RADIUS / D3_SHIP_COLLISION_RADIUS);

        // One hit kills here, so the lobby's three seconds are long enough to spend attacking:
        // players were being shot twice, or killed twice, before their own shield ran out.
        private const float SPAWN_INVULN_TIME = 1f;

        private const float BEAM_LIFETIME = 1.5f;
        private const float BEAM_PEAK_ALPHA = 0.45f;
        // The converted D3 widths overpower an Overload corridor, which is lit darker and
        // framed tighter than the ones they were drawn for. Scales the beam's cross-section
        // only: ring SPACING is a length along a beam whose length the shot fixes, so shrinking
        // it would pack in more rings and make the thing read brighter, not smaller.
        private const float BEAM_VISUAL_SCALE = 0.7f;
        private const float BEAM_CORE_RADIUS = 0.0625f * D3_UNIT * BEAM_VISUAL_SCALE;
        private const float BEAM_GLOW_RADIUS = 0.25f * D3_UNIT * BEAM_VISUAL_SCALE;
        private const float RING_SPACING = 3f * D3_UNIT;
        // g3_DrawPlanarRotatedBitmap takes half-extents, so D3's 1.0 +- 0.3 is a radius. The
        // rings are four times wider than the glow tube and are what reads as "the beam".
        private const float RING_RADIUS = 1f * D3_UNIT * BEAM_VISUAL_SCALE;
        private const float RING_RADIUS_PULSE = 0.3f * D3_UNIT * BEAM_VISUAL_SCALE;
        private const float RING_SPIN_TURNS_PER_SECOND = 4f;
        private const float RING_PHASE_STEP_TURNS = 9000f / 65536f;
        private const float TUBE_MESH_RADIUS = 0.2f;
        private const float RING_MESH_RADIUS = 1.2577f;
        private static readonly Color BEAM_CORE_COLOR = new Color(200f / 255f, 200f / 255f, 255f / 255f);
        private static readonly Color BEAM_GLOW_COLOR = new Color(96f / 255f, 96f / 255f, 168f / 255f);

        private static float massdriver_refire_time = 0f;
        private static float fire_shake_magnitude = 0f;
        private static bool active_shot = false;
        private static bool has_the_zoom_sound_effect_been_played = false;
        private static float start_time = 0f;

        private static AudioClip md_fire_audio;
        private static AudioClip md_zoom_audio;
        private static AudioClip md_indicator_audio;

        static MassdriverProjectile localplayer_md_projectile = new MassdriverProjectile();
        static MassdriverProjectile[] md_projectile_pool = new MassdriverProjectile[64];
        static readonly Dictionary<int, float> lastShotTimeByConnection = new Dictionary<int, float>();

        // Instareap was match mode 5 before it became a setting on top of any mode. Lobbies,
        // pilot prefs and older servers can still carry that value.
        public const MatchMode LEGACY_MATCH_MODE = (MatchMode)5;

        // MPSetupDefault clears it before every lobby: a stock server or match creator sends no private data
        public static bool Enabled = false;
        public static bool RapidFire = false;

        private static float CooldownTime
        {
            get { return RapidFire ? MD_RAPID_FIRE_COOLDOWN_TIME : MD_COOLDOWN_TIME; }
        }

        // Enabled survives leaving multiplayer until the next lobby resets it, so every
        // client-side gate must also require that a multiplayer match is actually running
        public static bool IsActive
        {
            get { return Enabled && GameplayManager.IsMultiplayerActive; }
        }

        public static bool IsActiveServer
        {
            get { return IsActive && Overload.NetworkManager.IsServer(); }
        }

        public static void AddProjectile(MassdriverProjectilePacket mpp)
        {
            MassdriverProjectile beam = FreeBeam();
            if (beam != null)
                beam.Fire(mpp.start, mpp.rot, mpp.forward, mpp.end);
        }

        // null once every slot is busy: a beam lives BEAM_LIFETIME and the cooldown caps how
        // many a full server can have in the air, so dropping one beats growing the pool
        private static MassdriverProjectile FreeBeam()
        {
            for (int i = 0; i < md_projectile_pool.Length; i++)
            {
                if (md_projectile_pool[i] == null)
                    md_projectile_pool[i] = new MassdriverProjectile();
                if (!md_projectile_pool[i].active)
                    return md_projectile_pool[i];
            }
            return null;
        }

        public static void UpdateBeams()
        {
            for (int i = 0; i < md_projectile_pool.Length; i++)
                if (md_projectile_pool[i] != null && md_projectile_pool[i].active)
                    md_projectile_pool[i].Update();
        }

        // Replay playback runs a local mission, so IsActive is false and none of the setting's
        // own hooks fire - the replay calls ShowBeam/UpdateBeams/ClearBeams for itself.
        // A recorded beam carries its length rather than its end point: both ends and the
        // direction are a rotation and a distance apart.
        public static void ShowBeam(Vector3 start, Quaternion rotation, float length)
        {
            InitialiseMeshes();
            EnsureSoundEffects();
            MassdriverProjectile beam = FreeBeam();
            if (beam == null)
                return;
            Vector3 forward = rotation * Vector3.forward;
            beam.Fire(start, rotation, forward, start + forward * length);
        }

        public static void ClearBeams()
        {
            for (int i = 0; i < md_projectile_pool.Length; i++)
                if (md_projectile_pool[i] != null)
                    md_projectile_pool[i].active = false;
        }

        public class MassdriverProjectilePacket : MessageBase
        {
            public uint victimNetId;    // 0 when the beam hit nobody; who fired is taken from the connection
            public Vector3 start;
            public Vector3 end;
            public Vector3 forward;
            public Quaternion rot;

            public override void Serialize(NetworkWriter writer)
            {
                writer.Write(victimNetId);
                writer.Write(start);
                writer.Write(end);
                writer.Write(forward);
                writer.Write(rot);
            }
            public override void Deserialize(NetworkReader reader)
            {
                victimNetId = reader.ReadUInt32();
                start = reader.ReadVector3();
                end = reader.ReadVector3();
                forward = reader.ReadVector3();
                rot = reader.ReadQuaternion();
            }
        }

        internal static void ClientRegisterHandlersPostfix()
        {
            if (Client.GetClient() == null)
                return;

            Client.GetClient().RegisterHandler(MessageTypes.MsgMassdriverProjectilePacket, OnClientMassdriverProjectilePacket);
        }

        private static void OnClientMassdriverProjectilePacket(NetworkMessage rawMsg)
        {
            MassdriverProjectilePacket rs = rawMsg.ReadMessage<MassdriverProjectilePacket>();
            AddProjectile(rs);
        }

        internal static void ServerRegisterHandlersPostfix()
        {
            NetworkServer.RegisterHandler(MessageTypes.MsgMassdriverProjectilePacket, OnServerMassdriverProjectilePacket);
        }

        private static void OnServerMassdriverProjectilePacket(NetworkMessage rawMsg)
        {
            // the handler is registered for every match, but the packet only means
            // anything while an instareap match is being played
            if (!Enabled || NetworkMatch.GetMatchState() != MatchState.PLAYING)
                return;

            MassdriverProjectilePacket shot = rawMsg.ReadMessage<MassdriverProjectilePacket>();
            int connection_id = rawMsg.conn.connectionId;

            // Step 1: the shooter is whoever sent the packet - the payload never says who fired
            Player shooter = Server.FindPlayerByConnectionId(connection_id);
            if (shooter == null)
            {
                Debug.LogFormat("INSTAREAP: shot from connection {0} without a player", connection_id);
                return;
            }
            if (shooter.m_spectator || !IsAlive(shooter))
            {
                Debug.LogFormat("INSTAREAP {0}: shot while not alive in the match", shooter.m_mp_name);
                return;
            }

            // Step 2: drop shots arriving faster than the weapon can fire, leaving slack for jitter
            float previousShotTime;
            if (lastShotTimeByConnection.TryGetValue(connection_id, out previousShotTime)
                && Time.time - previousShotTime < CooldownTime * 0.9f)
            {
                Debug.LogFormat("INSTAREAP {0}: shot {1:F2}s after the previous one, cooldown is {2}s",
                    shooter.m_mp_name, Time.time - previousShotTime, CooldownTime);
                return;
            }
            lastShotTimeByConnection[connection_id] = Time.time;

            // Step 3: nothing in the packet is trusted - garbage endpoints would be relayed
            // into every other client's Fire, which sizes its allocations from them
            if (!IsFinite(shot.start) || !IsFinite(shot.end) || !IsFinite(shot.forward) || !IsFinite(shot.rot)
                || (shot.end - shot.start).magnitude > MD_RANGE + 5f
                || Vector3.Distance(shot.start, shooter.c_player_ship.transform.position) > 30f) // generous: the ship keeps flying while the packet travels
            {
                Debug.LogFormat("INSTAREAP {0}: rejected beam from {1} to {2}", shooter.m_mp_name, shot.start, shot.end);
                return;
            }

            // Step 4: relay to everyone but the shooter, who drew it the moment they fired
            foreach (NetworkConnection networkConnection in NetworkServer.connections)
            {
                if (networkConnection != null && networkConnection.connectionId != connection_id)
                    networkConnection.SendByChannel(MessageTypes.MsgMassdriverProjectilePacket, shot, 0);
            }

            // Step 5: firing gives up what is left of the spawn shield, the way the engine's
            // own fire path does (PlayerShip.cs:6083). Server-side only, as there: the
            // clients' invuln bars are local countdowns and nothing resets them early.
            shooter.StopSpawnInvul();

            // Step 6: the shot shoves the shooter back, hit or miss. The beam's own line is
            // what pushes, not the packet's forward vector - the two agree for an honest
            // client, and this is the one the checks above already bounded.
            ApplyVelocity(shooter, -(shot.end - shot.start).normalized * MD_RECOIL_SPEED);

            // Step 7: a claimed hit only lands if the server can confirm it for itself
            if (shot.victimNetId == 0)
                return;

            Player victim = FindPlayerByNetId(shot.victimNetId);
            if (victim == null || !CanShotHit(shooter, victim, shot))
                return;

            // Descent 3 knocks the victim around from the collision itself and asks nothing
            // about damage on the way - collide_player_and_weapon's bump_two_objects runs
            // whatever ApplyDamageToPlayer did. So a spawn-protected ship gets thrown just
            // the same; it simply survives to fly out of it.
            ApplyVelocity(victim, KnockbackDirection(victim, shot) * MD_KNOCKBACK_SPEED);

            if (victim.m_invulnerable)
                return;

            victim.c_player_ship.ApplyDamage(new DamageInfo
            {
                owner = shooter.gameObject,
                damage = 999f,
                stun_multiplier = 0f,
                push_force = 0f,
                push_dir = Vector3.zero,
                pos = shot.end,
                type = DamageType.ENERGY,
            });
        }

        // D3 drives the kick along the collision normal rather than along the beam, which is
        // most of why its knockback reads as physical: a centre hit throws you straight back,
        // a graze shoves you aside. For a sphere sweep that normal runs from where the slug's
        // centre sat at contact to the ship's centre, so it falls out of the miss distance.
        private static Vector3 KnockbackDirection(Player victim, MassdriverProjectilePacket shot)
        {
            Vector3 beamDirection = (shot.end - shot.start).normalized;
            Vector3 toVictim = victim.c_player_ship.transform.position - shot.start;
            Vector3 closest = shot.start + beamDirection * Vector3.Dot(toVictim, beamDirection);
            Vector3 offset = victim.c_player_ship.transform.position - closest;

            float reach = MD_HIT_RADIUS + OVERLOAD_SHIP_RADIUS;
            float miss = offset.magnitude;
            if (miss < 0.001f || miss >= reach)
                return beamDirection;

            // where the slug's centre was when the two spheres touched
            Vector3 contact = closest - beamDirection * Mathf.Sqrt(reach * reach - miss * miss);
            return (victim.c_player_ship.transform.position - contact).normalized;
        }

        // The server owns every ship's physics and hands each client its own velocity back in
        // PlayerStateToClientMessage, so a kick applied here reaches the player it happened to
        // through their next rewind-and-replay and everyone else through the snapshot stream.
        // Nothing extra has to be sent. Only the linear half of D3's impulse is ported: the
        // engine clamps angular velocity to the ship's turn speed limit every tick while the
        // player is flying (PlayerShip.cs:3886), so a spin would be erased before it was seen.
        private static void ApplyVelocity(Player player, Vector3 delta)
        {
            Rigidbody body = player.c_player_ship == null ? null : player.c_player_ship.c_rigidbody;
            if (body == null || body.isKinematic)
                return;

            body.velocity += delta;
        }

        // The beam is traced on the shooter's machine, so the server re-checks everything it can
        // see for itself: the victim fit to fight, the beam no longer than the weapon reaches,
        // fired from the shooter's own ship, passing close to the victim, and not stopped by the
        // level on the way. Player-to-player blocking stays the shooter's call - only the client
        // knows where everyone stood when the trigger came up.
        private static bool CanShotHit(Player shooter, Player victim, MassdriverProjectilePacket shot)
        {
            if (victim == shooter || !IsAlive(victim) || NetworkMatch.ShouldIgnoreTeamDamage(victim, shooter))
                return false;

            Vector3 beam = shot.end - shot.start;
            float beamLength = beam.magnitude;
            if (beamLength < 0.01f || beamLength > MD_RANGE + 5f)
                return false;

            Vector3 beamDirection = beam / beamLength;
            // the muzzle sits 1.5m ahead of the ship, which keeps flying while the packet travels
            if (Vector3.Distance(shot.start, shooter.c_player_ship.transform.position) > 15f)
                return false;

            Vector3 victimPosition = victim.c_player_ship.transform.position;
            float distanceAlongBeam = Mathf.Clamp(Vector3.Dot(victimPosition - shot.start, beamDirection), 0f, beamLength);
            // generous: the server's view of the victim trails the shooter's by up to a round trip
            if (Vector3.Distance(shot.start + beamDirection * distanceAlongBeam, victimPosition) > 8f)
                return false;

            const int blockers = (1 << (int)UnityObjectLayers.LEVEL) | (1 << (int)UnityObjectLayers.DOOR) | (1 << (int)UnityObjectLayers.LAVA);
            RaycastHit blockedAt;
            return !Physics.Raycast(shot.start, beamDirection, out blockedAt, distanceAlongBeam, blockers, QueryTriggerInteraction.Ignore);
        }

        private static Player FindPlayerByNetId(uint netId)
        {
            foreach (Player player in Overload.NetworkManager.m_Players)
                if (player != null && player.netId.Value == netId)
                    return player;

            return null;
        }

        private static bool IsAlive(Player player)
        {
            return player.c_player_ship != null && !player.c_player_ship.m_dead && !player.c_player_ship.m_dying;
        }

        private static bool IsFinite(Vector3 v)
        {
            return IsFinite(v.x) && IsFinite(v.y) && IsFinite(v.z);
        }

        private static bool IsFinite(Quaternion q)
        {
            return IsFinite(q.x) && IsFinite(q.y) && IsFinite(q.z) && IsFinite(q.w);
        }

        private static bool IsFinite(float f)
        {
            return !float.IsNaN(f) && !float.IsInfinity(f);
        }

        internal static void NetworkMatchInitBeforeEachMatchPostfix()
        {
            lastShotTimeByConnection.Clear();
            fire_shake_magnitude = 0f;
        }

        // The lobby's respawn shield setting is handed to StartInvul here and nowhere else, and
        // StartInvul's own Rpc carries the duration to the clients, so replacing the argument
        // is the whole change - the HUD bar and the shield bubble both follow.
        internal static bool NetworkSpawnPlayerStartSpawnInvulPrefix(Player player)
        {
            if (!IsActiveServer)
                return true;

            player.m_spawn_invul_active = true;
            player.StartInvul(SPAWN_INVULN_TIME, true);
            return false;
        }

        // UNET reuses connection ids, so a new player must not inherit the previous occupant's cooldown stamp
        internal static void ServerOnDisconnectPostfix(NetworkMessage msg)
        {
            lastShotTimeByConnection.Remove(msg.conn.connectionId);
        }

        // The massdriver is not a WeaponType, so the engine's fire path would charge energy,
        // spawn a projectile and drive the weapon HUD for a weapon that does not exist. The
        // prefix takes the input instead of filtering its effects afterwards.
        internal static bool ControlsUpdateKeyPrefix(CCInput cc_type)
        {
            if (!IsActive || GameplayManager.IsDedicatedServer())
                return true;

            if (cc_type == CCInput.FIRE_WEAPON & GameplayManager.m_gameplay_state == GameplayState.PLAYING)
            {
                if (CanChargeShot() && massdriver_refire_time <= 0)
                {
                    if(IsFiringInputPressed(KeyPressed(cc_type), Controls.JoyButtonPressed(cc_type)) )
                    {
                        // Fire on release, as D3 does for every SFF_ZOOM battery: the press
                        // only opens the charge, and holding is what zooms.
                        if(!active_shot)
                        {
                            active_shot = true;
                            has_the_zoom_sound_effect_been_played = false;
                            start_time = Time.time;
                            MassdriverProjectile.PlayClipAtPoint(md_indicator_audio, GameManager.m_local_player.c_player_ship.transform.position, 1f, false);
                        }
                        else
                            UpdateZoom();
                    }
                    else
                    {
                        if(active_shot)
                        {
                            Fire();
                            active_shot = false;
                            ResetZoom();
                        }
                    }
                }
                return false;
            }
            if (cc_type == CCInput.FIRE_MISSILE & (KeyPressed(cc_type) | Controls.JoyButtonPressed(cc_type)) & GameplayManager.m_gameplay_state == GameplayState.PLAYING)
                return false;

            return true;
        }


        public static bool CanChargeShot()
        {
            PlayerShip ship = GameManager.m_local_player == null ? null : GameManager.m_local_player.c_player_ship;

            return ship != null
                && GameplayManager.m_game_type == GameType.MULTIPLAYER
                && GameplayManager.m_gameplay_state == GameplayState.PLAYING
                && NetworkMatch.GetMatchState() == MatchState.PLAYING
                && !ship.m_dead
                && !ship.m_dying;
        }

        public static void UpdateZoom()
        {
            if (GameManager.m_viewer == null)
                return;

            float time = Time.time - start_time;
            if(time > MD_TIME_TILL_ZOOM_KICKS_IN)
            {
                float time_since_zoom_started = time - MD_TIME_TILL_ZOOM_KICKS_IN;
                GameManager.m_viewer.c_camera.fieldOfView = DEFAULT_FOV[MenuManager.opt_fov] * Mathf.Max(0.35f, 1f - (0.65f * time_since_zoom_started));
                if (!has_the_zoom_sound_effect_been_played)
                {
                    MassdriverProjectile.PlayClipAtPoint(md_zoom_audio, GameManager.m_local_player.c_player_ship.transform.position, 1f, false);
                    has_the_zoom_sound_effect_been_played = true;
                }
            }
        }

        public static void ResetZoom()
        {
            if (GameManager.m_viewer != null)
                GameManager.m_viewer.c_camera.fieldOfView = DEFAULT_FOV[MenuManager.opt_fov];
        }

        static bool IsFiringInputPressed(bool joy, bool mouse)
        {
            return joy | mouse;
        }

        static void Fire()
        {
            if (localplayer_md_projectile == null)
                return;

            PlayerShip ship = GameManager.m_local_player.c_player_ship;
            // the muzzle sits inside the ship's own hitbox, so it has to be out of the way for the
            // trace - and back afterwards whatever happens, or this player can never be hit again
            ship.c_mesh_collider.enabled = false;
            try
            {
                // under rapid fire the previous beam is still fading, so the shot takes a pooled one
                MassdriverProjectile beam = localplayer_md_projectile.active ? FreeBeam() : null;
                (beam ?? localplayer_md_projectile).Fire(ship.transform.position + ship.transform.forward * 1.5f, ship.transform.rotation, ship.transform.forward, Vector3.zero, false);
            }
            finally
            {
                ship.c_mesh_collider.enabled = true;
            }
            massdriver_refire_time = CooldownTime;
        }

        private static bool KeyPressed(CCInput cc_type)
        {
            for (int i = 0; i < 2; i++)
            {
                if (Controls.GetKeyInput(cc_type, i))
                {
                    return true;
                }
            }
            return false;
        }

        public static readonly float[] DEFAULT_FOV = new float[]
        {
        68f,
        70f,
        72f,
        74f,
        76f,
        78f,
        80f,
        82f,
        84f,
        86f,
        88f,
        90f
        };

        internal static void PlayerShipAwakePostfix()
        {
            if (!IsActive)
                return;

            InitialiseMeshes();
            EnsureSoundEffects();
        }

        // Start the match with a fresh cooldown. Hooked here rather than at the ship's Awake:
        // isLocalPlayer is not assigned yet there, and resetting for ANY spawning ship let the
        // local player fire early whenever someone respawned or joined.
        internal static void PlayerOnStartLocalPlayerPostfix()
        {
            if (!IsActive)
                return;

            massdriver_refire_time = 0f;
        }

        // Nothing to pick up in instareap: every ship carries the same massdriver and one hit
        // kills, so map powerups and death spew would be noise. Item.Spew is the chokepoint
        // every runtime item passes through - the match-start burst, the respawn nodes, the
        // super powerups and PlayerShip.SpewItemsOnDeath all end up here.
        internal static bool ItemSpewPrefix()
        {
            return !IsActiveServer;
        }

        // ...and the timer that drives most of them, because SpawnSuperPowerup reports success
        // whether or not an item was created: left running it would announce supers to the
        // whole match that nothing ever spawns.
        internal static bool NetworkMatchMaybeSpawnPowerupPrefix()
        {
            return !IsActiveServer;
        }

        internal static void GameManagerUpdatePrefix()
        {
            if (!IsActive || GameplayManager.IsDedicatedServer())
                return;

            if (massdriver_refire_time >= 0f)
                massdriver_refire_time -= Time.deltaTime;

            if (active_shot && !MPInstareap.CanChargeShot())
            {
                active_shot = false;
                MPInstareap.ResetZoom();
            }

            if (localplayer_md_projectile == null)
                localplayer_md_projectile = new MassdriverProjectile();

            if (localplayer_md_projectile.active)
                localplayer_md_projectile.Update();

            UpdateBeams();
        }

        public static void InitialiseMeshes()
        {
            if (MassdriverProjectile.mesh_beam != null)
                return;

            MassdriverProjectile.mesh_beam = PrepareBeamMesh(MassdriverProjectile.GenerateBeamMesh());
            MassdriverProjectile.mesh_halo = PrepareBeamMesh(MassdriverProjectile.GenerateHaloMesh());
            MassdriverProjectile.mesh_torus = PrepareBeamMesh(MassdriverProjectile.GenerateTorusMesh());
        }

        // Descent 3 draws the beam with no back-face rejection, so looking down it you get the
        // far wall of each tube over the near one and the additive core clips to white. Unity
        // culls back faces, so the winding is mirrored into the mesh instead. The white vertex
        // colours are for the unlit shader, which tints by them.
        private static Mesh PrepareBeamMesh(Mesh mesh)
        {
            int[] front = mesh.triangles;
            int[] both = new int[front.Length * 2];
            Array.Copy(front, both, front.Length);
            for (int i = 0; i < front.Length; i += 3)
            {
                both[front.Length + i] = front[i];
                both[front.Length + i + 1] = front[i + 2];
                both[front.Length + i + 2] = front[i + 1];
            }
            mesh.triangles = both;

            Color[] colors = new Color[mesh.vertexCount];
            for (int i = 0; i < colors.Length; i++)
                colors[i] = Color.white;
            mesh.colors = colors;

            return mesh;
        }

   


        public class MassdriverProjectile
        {
            public bool active;
            float start_time;
            float relative_time;
            int number_of_tori;
            Matrix4x4 translation_matrix_beam;
            Matrix4x4 translation_matrix_halo;
            Matrix4x4[] translation_matrix_torus;
            Quaternion rotation;
            Vector3 forward;
            Vector3 start_position;
            Vector3 end_position;
            Vector3 position_delta;
            Vector3 scaling_vector_beam;
            Vector3 scaling_vector_halo;
            Vector3[] scaling_vectors_torus;
            Material mat_beam;
            Material mat_halo;
            Material mat_torus;
            public static Mesh mesh_beam;
            public static Mesh mesh_halo;
            public static Mesh mesh_torus;

            public void Fire(Vector3 pos, Quaternion rot, Vector3 forward_vector, Vector3 _end_position, bool shot_by_non_local_player = true)
            {
                this.active = true;
                this.start_time = Time.time;
                this.relative_time = 0f;
                this.start_position = pos;
                this.forward = forward_vector;
                this.rotation = rot;
                if (!shot_by_non_local_player)
                    CalculateAndSetEndPosition();
                else
                    end_position = _end_position;
                position_delta = end_position - start_position;


                // a relayed packet chooses the endpoints, so never allocate more rings than MD_RANGE can produce
                number_of_tori = Mathf.Min((int)(position_delta.magnitude / RING_SPACING), (int)(MD_RANGE / RING_SPACING));
                this.translation_matrix_beam = new Matrix4x4();
                this.translation_matrix_halo = new Matrix4x4();
                this.translation_matrix_torus = new Matrix4x4[number_of_tori];
                this.scaling_vectors_torus = new Vector3[number_of_tori];

                if (mat_beam == null | mat_halo == null | mat_torus == null)
                {
                    this.mat_beam = GenerateBeamMaterial(3001);
                    this.mat_halo = GenerateBeamMaterial(3001);
                    this.mat_torus = GenerateBeamMaterial(3000);
                }

                ApplyFade(0f);

                GameManager.m_light_manager.CreateLightFlash(end_position, Color.white * 0.8f, 3f, 10f, 0.9f, false);


                ExplosionManager.CreateSimpleExplosion(end_position);
                ImpactMarks.OnBeamHit(start_position, end_position);
                PlayClipAtPoint(md_fire_audio, start_position, 1f, shot_by_non_local_player);
                if (!shot_by_non_local_player) fire_shake_magnitude = Mathf.Min(fire_shake_magnitude + MD_SHAKE_MAGNITUDE, 120f);
                Draw();
                Replay.Recorder.MassdriverProjectileFirePostfix(pos, rot, end_position);
            }

            public static void PlayClipAtPoint(AudioClip clip, Vector3 position, float volume, bool spatialize = true)
            {
                if (clip == null)
                    return;

                GameObject gameObject = new GameObject("One shot audio");
                gameObject.transform.position = position;
                AudioSource audioSource = (AudioSource)gameObject.AddComponent(typeof(AudioSource));
                audioSource.clip = clip;
                audioSource.priority = 0;
                audioSource.spatialBlend = spatialize ? 1f : 0f;
                audioSource.volume = volume * (float)(MenuManager.opt_volume_sfx / 100f);
                audioSource.Play();
                UnityEngine.Object.Destroy(gameObject, clip.length * ((Time.timeScale >= 0.01f) ? Time.timeScale : 0.01f));
            }

            private void CalculateAndSetEndPosition()
            {
                // Descent 3 runs two traces and so does this. The beam you see is a zero-radius
                // line (WeaponFire.cpp:1972) and draws to wherever the shot was actually pointed;
                // the slug that does the damage is swept as a sphere (physics.cpp:983), so a
                // graze still counts and the beam still passes behind the ship it grazed.
                const int layerMask = (1 << (int)UnityObjectLayers.LEVEL) | (1 << (int)UnityObjectLayers.DOOR) | (1 << (int)UnityObjectLayers.LAVA) | (1 << (int)UnityObjectLayers.PLAYER_MESH);
                RaycastHit hitInfo;
                bool hitSomething = FirstTargetHit(Physics.RaycastAll(start_position, forward, MD_RANGE, layerMask, QueryTriggerInteraction.Ignore), out hitInfo);
                end_position = hitSomething ? hitInfo.point : start_position + forward * MD_RANGE;

                // whatever stopped the line also stops the sphere, so the sweep never reaches
                // through a wall for a ship standing behind it
                RaycastHit sweepInfo;
                bool sweptSomeone = FirstTargetHit(Physics.SphereCastAll(start_position, MD_HIT_RADIUS, forward,
                    hitSomething ? hitInfo.distance : MD_RANGE,
                    1 << (int)UnityObjectLayers.PLAYER_MESH, QueryTriggerInteraction.Ignore), out sweepInfo);

                // sweepInfo is only filled in on a hit - reading its collider after a miss throws
                PlayerMeshCollider pmc = sweptSomeone ? sweepInfo.collider.GetComponentInParent<PlayerMeshCollider>() : null;

                // a sphere cast can miss a collider it already overlaps where it starts, so
                // point blank falls back to the line, which has no such blind spot
                if (pmc == null && hitSomething)
                    pmc = hitInfo.collider.GetComponentInParent<PlayerMeshCollider>();

                // the server rules on the hit itself; it only needs to know who was claimed
                MassdriverProjectilePacket mpp = new MassdriverProjectilePacket
                {
                    victimNetId = pmc != null && pmc.c_player != null ? pmc.c_player.netId.Value : 0u,
                    start = start_position,
                    end = end_position,
                    forward = forward,
                    rot = rotation,
                };
                Client.GetClient().SendByChannel(MessageTypes.MsgMassdriverProjectilePacket, mpp, 0);
            }

            // Nearest hit that is not a teammate the match protects from team damage: such a
            // ship neither stops the beam nor takes the shot. False when nothing else was hit.
            private static bool FirstTargetHit(RaycastHit[] hits, out RaycastHit first)
            {
                first = default(RaycastHit);
                bool found = false;
                foreach (RaycastHit hit in hits)
                {
                    if (found && hit.distance >= first.distance)
                        continue;
                    PlayerMeshCollider pmc = hit.collider.GetComponentInParent<PlayerMeshCollider>();
                    if (pmc != null && pmc.c_player != null && NetworkMatch.ShouldIgnoreTeamDamage(pmc.c_player, GameManager.m_local_player))
                        continue;
                    first = hit;
                    found = true;
                }
                return found;
            }

            public void Update()
            {
                relative_time = Time.time - start_time;

                ApplyFade(relative_time);
                Draw();

                if (relative_time >= BEAM_LIFETIME)
                    active = false;
            }

            private void ApplyFade(float elapsed)
            {
                float alpha = BEAM_PEAK_ALPHA * Mathf.Clamp01(1f - elapsed / BEAM_LIFETIME);

                SetBeamColor(mat_beam, BEAM_CORE_COLOR, alpha);
                SetBeamColor(mat_halo, BEAM_GLOW_COLOR, alpha);
                SetBeamColor(mat_torus, BEAM_GLOW_COLOR, alpha);
            }

            // The colour is premultiplied because the blend is additive: nothing reads the alpha
            // channel, so fading the beam means fading the colour itself. Both properties are
            // written, since which one carries the beam depends on which shader resolved.
            private static void SetBeamColor(Material material, Color color, float alpha)
            {
                material.SetColor("_Color", new Color(color.r * alpha, color.g * alpha, color.b * alpha, alpha));
                material.SetColor("_EmissionColor", new Color(color.r * alpha, color.g * alpha, color.b * alpha, 1f));
            }


            private void Draw()
            {
                float beam_length = position_delta.magnitude;
                Vector3 beam_center = start_position + (0.5f * position_delta);

                scaling_vector_beam.x = BEAM_CORE_RADIUS / TUBE_MESH_RADIUS;
                scaling_vector_beam.y = scaling_vector_beam.x;
                scaling_vector_beam.z = beam_length;
                translation_matrix_beam.SetTRS(beam_center, rotation, scaling_vector_beam);
                Graphics.DrawMesh(mesh_beam, translation_matrix_beam, mat_beam, 0, GameManager.m_viewer.c_camera);

                scaling_vector_halo.x = BEAM_GLOW_RADIUS / TUBE_MESH_RADIUS;
                scaling_vector_halo.y = scaling_vector_halo.x;
                scaling_vector_halo.z = beam_length;
                translation_matrix_halo.SetTRS(beam_center, rotation, scaling_vector_halo);
                Graphics.DrawMesh(mesh_halo, translation_matrix_halo, mat_halo, 0, GameManager.m_viewer.c_camera);

                float spin = relative_time * RING_SPIN_TURNS_PER_SECOND * 2f * Mathf.PI;
                Vector3 ring_step = (RING_SPACING / beam_length) * position_delta;
                for (int i = 1; i < number_of_tori; i++)
                {
                    float pulse = Mathf.Sin(spin + i * RING_PHASE_STEP_TURNS * 2f * Mathf.PI);
                    float ring_scale = (RING_RADIUS + pulse * RING_RADIUS_PULSE) / RING_MESH_RADIUS;
                    scaling_vectors_torus[i].x = ring_scale;
                    scaling_vectors_torus[i].y = ring_scale;
                    scaling_vectors_torus[i].z = ring_scale;
                    translation_matrix_torus[i].SetTRS(start_position + i * ring_step, rotation, scaling_vectors_torus[i]);
                    Graphics.DrawMesh(mesh_torus, translation_matrix_torus[i], mat_torus, 0, GameManager.m_viewer.c_camera);
                }
            }

            // Descent 3 draws every part of the beam unlit - LS_FLAT_GOURAUD on the tubes,
            // LS_NONE on the rings - so the colour in its source is the colour on screen.
            // Unity's Standard shader is lit and an Overload corridor swallows it, which is
            // why the port read dim. Hidden/Internal-Colored is the one unlit shader every
            // Unity build carries: the engine draws with it itself, so asset stripping cannot
            // remove it. If it ever cannot be resolved, Standard still gets the colour through
            // _EmissionColor, which its forward pass adds after the BRDF.
            private static Shader beam_shader;

            private static Material GenerateBeamMaterial(int render_queue)
            {
                if (beam_shader == null)
                    beam_shader = Shader.Find("Hidden/Internal-Colored") ?? Shader.Find("Standard");

                Material material = new Material(beam_shader);
                material.SetFloat("_Mode", 3);
                material.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.One);
                material.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
                material.SetInt("_ZWrite", 0);
                // the meshes already carry both faces; Internal-Colored would otherwise draw
                // them a second time and double the brightness
                material.SetInt("_Cull", (int)UnityEngine.Rendering.CullMode.Back);
                material.DisableKeyword("_ALPHATEST_ON");
                material.DisableKeyword("_ALPHABLEND_ON");
                material.EnableKeyword("_ALPHAPREMULTIPLY_ON");
                material.EnableKeyword("_EMISSION");
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                material.renderQueue = render_queue;
                return material;
            }

            public static Mesh GenerateTorusMesh()
            {
                var mesh = new Mesh
                {
                    name = "Massdriver Projectile Torus Mesh"
                };
                mesh.vertices = new Vector3[] {
                   new Vector3(-0.073384f,-1.249905f,-0.001664f),
                   new Vector3(0.064259f,-1.227861f,0.123023f),
                   new Vector3(0.074549f,-1.137394f,0.215399f),
                   new Vector3(-0.056394f,-0.884123f,0.216761f),
                   new Vector3(0.103047f,-0.782722f,0.127542f),
                   new Vector3(-0.005378f,-0.754625f,-0.001834f),
                   new Vector3(0.099301f,-0.782817f,-0.126107f),
                   new Vector3(0.133426f,-0.878904f,-0.215995f),
                   new Vector3(-0.132723f,-1.008130f,-0.250626f),
                   new Vector3(0.297882f,-1.099983f,-0.218047f),
                   new Vector3(-0.014431f,-1.223461f,-0.123362f),
                   new Vector3(0.250364f,-1.227725f,0.001684f),
                   new Vector3(0.559072f,-0.856977f,0.249630f),
                   new Vector3(0.459612f,-0.760941f,0.215995f),
                   new Vector3(0.241593f,-0.711708f,0.000000f),
                   new Vector3(0.508491f,-0.880732f,-0.250000f),
                   new Vector3(0.468637f,-1.131388f,-0.125372f),
                   new Vector3(0.638258f,-1.081881f,-0.002880f),
                   new Vector3(0.539500f,-1.094000f,0.125095f),
                   new Vector3(0.577732f,-0.972042f,0.216855f),
                   new Vector3(0.392975f,-0.680654f,0.122034f),
                   new Vector3(0.388541f,-0.683658f,-0.123429f),
                   new Vector3(0.499763f,-0.569871f,0.000000f),
                   new Vector3(0.546909f,-0.688961f,-0.216415f),
                   new Vector3(0.922274f,-0.808812f,0.125711f),
                   new Vector3(0.789392f,-0.809629f,-0.216855f),
                   new Vector3(0.869186f,-0.857455f,-0.127439f),
                   new Vector3(0.941799f,-0.825935f,0.000000f),
                   new Vector3(0.953555f,-0.617518f,0.217074f),
                   new Vector3(0.652583f,-0.448578f,0.126273f),
                   new Vector3(0.681363f,-0.411546f,-0.123841f),
                   new Vector3(0.768932f,-0.427224f,0.216415f),
                   new Vector3(0.799788f,-0.376046f,-0.216271f),
                   new Vector3(0.900790f,-0.455911f,-0.249766f),
                   new Vector3(1.161397f,-0.481067f,0.000000f),
                   new Vector3(0.922454f,-0.400007f,0.250000f),
                   new Vector3(0.699241f,-0.283814f,0.001834f),
                   new Vector3(1.070397f,-0.380585f,-0.217074f),
                   new Vector3(1.127509f,-0.473775f,-0.125712f),
                   new Vector3(1.154106f,-0.395852f,0.123959f),
                   new Vector3(1.107274f,-0.210010f,0.216701f),
                   new Vector3(0.879973f,-0.055355f,0.215701f),
                   new Vector3(0.768071f,-0.162073f,0.124942f),
                   new Vector3(1.248791f,-0.090389f,0.001664f),
                   new Vector3(1.216554f,-0.075375f,0.125355f),
                   new Vector3(1.010447f,0.123783f,0.250319f),
                   new Vector3(0.755018f,0.057367f,-0.002440f),
                   new Vector3(0.789081f,-0.003727f,-0.126107f),
                   new Vector3(0.880660f,0.074229f,-0.216271f),
                   new Vector3(1.010447f,0.123783f,-0.249681f),
                   new Vector3(1.217843f,-0.079822f,-0.122646f),
                   new Vector3(1.112425f,0.218239f,0.217542f),
                   new Vector3(0.781519f,0.095164f,0.123322f),
                   new Vector3(1.123063f,0.149554f,-0.216163f),
                   new Vector3(1.230080f,0.238524f,-0.001684f),
                   new Vector3(1.177618f,0.327852f,0.127605f),
                   new Vector3(1.163700f,0.385422f,-0.128742f),
                   new Vector3(0.778289f,0.430981f,0.216646f),
                   new Vector3(0.742460f,0.254991f,-0.124771f),
                   new Vector3(1.123476f,0.554037f,0.000000f),
                   new Vector3(0.703668f,0.349789f,0.125670f),
                   new Vector3(0.653202f,0.377126f,0.000000f),
                   new Vector3(0.733626f,0.490193f,-0.216304f),
                   new Vector3(0.976412f,0.566926f,-0.217175f),
                   new Vector3(0.922274f,0.808812f,0.125711f),
                   new Vector3(0.937931f,0.626705f,0.216541f),
                   new Vector3(0.629373f,0.820214f,0.250000f),
                   new Vector3(0.619909f,0.485326f,-0.123322f),
                   new Vector3(0.765924f,0.657752f,-0.250234f),
                   new Vector3(0.941799f,0.825936f,0.000000f),
                   new Vector3(0.516151f,0.597438f,0.122590f),
                   new Vector3(0.827226f,0.908537f,-0.125829f),
                   new Vector3(0.615584f,0.955888f,0.216167f),
                   new Vector3(0.455120f,0.601958f,0.001834f),
                   new Vector3(0.647552f,0.934527f,-0.216167f),
                   new Vector3(0.695940f,1.041548f,0.000000f),
                   new Vector3(0.452303f,0.754453f,0.216415f),
                   new Vector3(0.336719f,0.716147f,-0.124466f),
                   new Vector3(0.441738f,0.762489f,-0.216773f),
                   new Vector3(0.551729f,1.086793f,0.125091f),
                   new Vector3(0.272321f,0.980900f,-0.250319f),
                   new Vector3(0.410520f,1.182845f,0.001664f),
                   new Vector3(0.114895f,0.788381f,0.126205f),
                   new Vector3(0.188214f,0.729793f,-0.001728f),
                   new Vector3(0.395852f,1.154107f,-0.123959f),
                   new Vector3(0.165655f,1.213945f,0.123281f),
                   new Vector3(-0.019554f,1.141735f,0.218200f),
                   new Vector3(0.126986f,0.869972f,0.215952f),
                   new Vector3(0.002361f,0.886355f,-0.215308f),
                   new Vector3(0.000000f,1.145473f,-0.217287f),
                   new Vector3(0.008964f,1.257708f,0.003057f),
                   new Vector3(-0.055565f,1.008062f,0.249766f),
                   new Vector3(-0.066466f,0.788561f,-0.124466f),
                   new Vector3(0.075375f,1.216554f,-0.125355f),
                   new Vector3(-0.140001f,0.744139f,0.002440f),
                   new Vector3(-0.401729f,1.161193f,0.126293f),
                   new Vector3(-0.270049f,0.842054f,0.216770f),
                   new Vector3(-0.378529f,0.942534f,-0.249698f),
                   new Vector3(-0.307984f,1.181465f,-0.127439f),
                   new Vector3(-0.402604f,1.186035f,-0.003449f),
                   new Vector3(-0.252526f,0.743919f,0.124939f),
                   new Vector3(-0.630248f,0.943234f,0.216766f),
                   new Vector3(-0.562393f,0.841681f,0.250000f),
                   new Vector3(-0.448578f,0.652583f,-0.126273f),
                   new Vector3(-0.440413f,0.762818f,-0.216400f),
                   new Vector3(-0.632284f,0.940922f,-0.217542f),
                   new Vector3(-0.695939f,1.041548f,-0.000000f),
                   new Vector3(-0.520917f,0.593993f,0.124542f),
                   new Vector3(-0.495384f,0.574446f,-0.002596f),
                   new Vector3(-0.670249f,1.017664f,-0.126355f),
                   new Vector3(-0.857454f,0.869186f,0.127439f),
                   new Vector3(-0.706817f,0.542360f,0.215899f),
                   new Vector3(-0.997315f,0.765266f,-0.000000f),
                   new Vector3(-0.778506f,0.429189f,-0.215995f),
                   new Vector3(-0.870320f,0.525678f,-0.250000f),
                   new Vector3(-1.013246f,0.696494f,-0.123023f),
                   new Vector3(-0.937527f,0.627778f,0.216282f),
                   new Vector3(-0.999844f,0.256048f,0.250440f),
                   new Vector3(-0.711776f,0.345871f,-0.124167f),
                   new Vector3(-1.048901f,0.453366f,-0.217450f),
                   new Vector3(-1.131388f,0.468637f,0.125372f),
                   new Vector3(-0.722637f,0.313359f,0.124792f),
                   new Vector3(-0.714444f,0.250825f,0.002440f),
                   new Vector3(-1.186181f,0.402654f,-0.000000f),
                   new Vector3(-1.095872f,0.277205f,0.217219f),
                   new Vector3(-0.879973f,0.055356f,0.215701f),
                   new Vector3(-1.210337f,0.171338f,-0.127605f),
                   new Vector3(-1.250690f,0.075926f,0.001684f),
                   new Vector3(-1.225744f,-0.096558f,0.123023f),
                   new Vector3(-0.788710f,0.000000f,0.124760f),
                   new Vector3(-0.783456f,0.046128f,-0.124128f),
                   new Vector3(-0.879823f,-0.131871f,-0.216646f),
                   new Vector3(-1.010114f,-0.066206f,-0.250000f),
                   new Vector3(-1.110133f,-0.242412f,0.216809f),
                   new Vector3(-0.750368f,-0.040436f,-0.000000f),
                   new Vector3(-1.123855f,-0.147958f,-0.215594f),
                   new Vector3(-1.226309f,-0.252617f,-0.001664f),
                   new Vector3(-0.731781f,-0.315027f,-0.126205f),
                   new Vector3(-1.197711f,-0.227728f,-0.123972f),
                   new Vector3(-0.885063f,-0.498316f,0.249698f),
                   new Vector3(-0.795112f,-0.392105f,0.217368f),
                   new Vector3(-0.708576f,-0.349431f,0.124542f),
                   new Vector3(-0.683087f,-0.329827f,-0.002596f),
                   new Vector3(-1.121092f,-0.559592f,0.001684f),
                   new Vector3(-1.024294f,-0.673476f,0.128742f),
                   new Vector3(-0.761824f,-0.683077f,-0.249630f),
                   new Vector3(-0.893896f,-0.710558f,-0.218200f),
                   new Vector3(-1.069040f,-0.593967f,-0.125322f),
                   new Vector3(-0.842010f,-0.763992f,0.216167f),
                   new Vector3(-0.664431f,-0.579610f,-0.215701f),
                   new Vector3(-0.931972f,-0.836661f,-0.000000f),
                   new Vector3(-0.489544f,-0.732653f,0.215158f),
                   new Vector3(-0.521370f,-0.586604f,0.124127f),
                   new Vector3(-0.459160f,-0.598388f,-0.000000f),
                   new Vector3(-0.476318f,-0.627342f,-0.124542f),
                   new Vector3(-0.814212f,-0.906964f,-0.125091f),
                   new Vector3(-0.688505f,-1.045758f,-0.001664f),
                   new Vector3(-0.555461f,-1.095034f,0.129057f),
                   new Vector3(-0.277692f,-0.997421f,0.250461f),
                   new Vector3(-0.431884f,-1.042659f,0.217665f),
                   new Vector3(-0.258734f,-0.747869f,0.124167f),
                   new Vector3(-0.337077f,-0.813777f,-0.216400f),
                   new Vector3(-0.345131f,-1.082610f,-0.216809f),
                   new Vector3(-0.478758f,-1.124750f,-0.127605f),
                   new Vector3(-0.397041f,-1.188423f,0.001684f),
                   new Vector3(-0.246313f,-0.709707f,0.000998f),
                   new Vector3(-0.208680f,-0.758159f,-0.123429f),
                };

                mesh.triangles = new int[] {
                    11,1,0,12,3,158,14,6,5,7,15,8,9,16,10,16,11,10,11,18,1,18,2,1,19,12,2,13,20,4,21,7,6,22,21,14,25,16,9,27,24,17,28,12,19,29,22,20,22,30,21,30,23,21,23,33,15,34,24,27,28,35,12,35,31,12,36,30,22,37,26,25,38,27,26,34,39,24,39,28,24,40,35,28,31,42,29,42,36,29,43,39,34,44,40,39,40,45,35,45,41,35,36,47,30,47,32,30,32,49,33,49,37,33,50,34,38,51,45,40,41,52,42,52,46,42,53,50,37,54,44,43,55,51,44,53,56,50,50,54,43,57,52,41,58,48,47,59,55,54,60,46,52,61,58,46,55,65,51,65,45,51,66,57,45,67,62,58,68,63,49,69,64,59,63,71,56,71,59,56,73,67,61,74,71,63,75,64,69,66,76,57,76,70,57,67,78,62,78,68,62,75,79,64,79,72,64,78,80,68,80,74,68,81,79,75,82,73,70,74,84,71,84,75,71,81,85,79,85,72,79,86,66,72,66,87,76,87,82,76,88,80,78,80,89,74,89,84,74,90,85,81,91,87,66,89,93,84,84,90,81,94,92,83,95,86,85,96,82,87,88,97,80,89,98,93,96,100,82,100,94,82,98,99,90,86,102,91,102,96,91,92,104,88,104,97,88,106,95,99,100,108,94,108,103,94,105,109,98,109,99,98,110,101,95,102,111,96,111,107,96,112,110,106,104,114,97,114,105,97,115,106,109,110,116,101,116,102,101,118,113,103,119,115,105,112,120,110,120,116,110,111,121,107,121,108,107,122,118,108,123,120,112,124,117,116,119,126,115,126,123,115,127,120,123,125,129,121,129,122,121,130,113,118,113,132,114,132,119,114,129,134,122,134,130,122,135,126,119,138,127,126,139,125,117,140,129,125,129,142,134,142,137,134,143,128,136,144,133,128,132,146,135,135,147,138,147,136,138,149,145,131,139,151,140,140,152,141,152,142,141,153,137,142,154,149,137,146,155,147,155,150,147,150,157,144,157,148,144,148,158,139,158,151,139,159,158,148,160,153,152,154,161,149,161,145,149,146,163,155,163,156,155,164,157,156,165,154,153,166,161,154,8,162,145,3,160,151,164,1,157,157,2,159,160,5,165,5,166,165,10,164,163,4,5,160,5,6,166,6,7,166,10,11,0,2,12,158,12,13,3,3,13,4,4,14,5,8,15,9,11,17,18,18,19,2,4,20,14,14,21,6,16,17,11,20,22,14,21,23,7,7,23,15,17,24,18,18,24,19,15,25,9,25,26,16,16,26,17,24,28,19,13,29,20,26,27,17,12,31,13,13,31,29,30,32,23,23,32,33,15,33,25,29,36,22,33,37,25,37,38,26,38,34,27,39,40,28,35,41,31,31,41,42,43,44,39,42,46,36,36,46,47,47,48,32,32,48,49,37,50,38,50,43,34,44,51,40,49,53,37,54,55,44,50,56,54,45,57,41,46,58,47,57,60,52,60,61,46,58,62,48,48,62,49,49,63,53,53,63,56,56,59,54,59,64,55,55,64,65,65,66,45,61,67,58,62,68,49,57,70,60,60,70,61,71,69,59,64,72,65,65,72,66,70,73,61,68,74,63,73,77,67,67,77,78,71,75,69,76,82,70,82,83,73,73,83,77,84,81,75,85,86,72,77,88,78,86,91,66,83,92,77,77,92,88,84,93,90,82,94,83,90,95,85,91,96,87,80,97,89,93,98,90,90,99,95,95,101,86,86,101,102,94,103,92,92,103,104,97,105,89,89,105,98,96,107,100,100,107,108,109,106,99,106,110,95,103,113,104,104,113,114,105,115,109,115,112,106,116,117,102,102,117,111,108,118,103,114,119,105,121,122,108,120,124,116,115,123,112,117,125,111,111,125,121,127,128,120,120,128,124,122,130,118,130,131,113,113,131,132,126,127,123,128,133,124,124,133,117,132,135,119,127,136,128,134,137,130,130,137,131,135,138,126,138,136,127,133,139,117,139,140,125,140,141,129,129,141,142,143,144,128,131,145,132,132,145,146,135,146,147,147,143,136,144,148,133,133,148,139,137,149,131,143,150,144,147,150,143,140,151,152,152,153,142,153,154,137,150,156,157,155,156,150,157,159,148,151,160,152,145,162,146,146,162,163,160,165,153,165,166,154,161,8,145,163,164,156,158,3,151,164,0,1,157,1,2,159,2,158,166,7,161,161,7,8,162,10,163,10,0,164,3,4,160,8,9,162,162,9,10,
                };

                mesh.uv = new Vector2[] {
                   new Vector2(0.592000f, 0.750000f),
                   new Vector2(0.490669f, 0.500000f),
                   new Vector2(0.585329f, 0.666667f),
                   new Vector2(0.456618f, 0.750000f),
                   new Vector2(0.582271f, 0.083333f),
                   new Vector2(0.523902f, 0.166667f),
                   new Vector2(0.498893f, 0.000000f),
                   new Vector2(0.583227f, 0.250000f),
                   new Vector2(0.542173f, 0.333333f),
                   new Vector2(0.562464f, 0.416667f),
                   new Vector2(0.572917f, 0.583333f),
                   new Vector2(0.508295f, 0.583333f),
                   new Vector2(0.489873f, 0.833333f),
                   new Vector2(0.583312f, 0.916667f),
                   new Vector2(0.520115f, 0.083333f),
                   new Vector2(0.479061f, 0.250000f),
                   new Vector2(0.498146f, 0.416667f),
                   new Vector2(0.658559f, 0.666667f),
                   new Vector2(0.510427f, 0.666667f),
                   new Vector2(0.586567f, 0.833333f),
                   new Vector2(0.520791f, 0.916667f),
                   new Vector2(0.614575f, 0.000000f),
                   new Vector2(0.623005f, 0.333333f),
                   new Vector2(0.675418f, 0.250000f),
                   new Vector2(0.584809f, 0.500000f),
                   new Vector2(0.635417f, 0.500000f),
                   new Vector2(0.686657f, 0.416667f),
                   new Vector2(0.635411f, 0.583333f),
                   new Vector2(0.654144f, 0.916667f),
                   new Vector2(0.614575f, 1.000000f),
                   new Vector2(0.606771f, 0.166667f),
                   new Vector2(0.688608f, 0.000000f),
                   new Vector2(0.769459f, 0.250000f),
                   new Vector2(0.687529f, 0.500000f),
                   new Vector2(0.684897f, 0.750000f),
                   new Vector2(0.669269f, 0.833333f),
                   new Vector2(0.695617f, 0.333333f),
                   new Vector2(0.626062f, 0.416667f),
                   new Vector2(0.697410f, 0.583333f),
                   new Vector2(0.720172f, 0.666667f),
                   new Vector2(0.716897f, 0.916667f),
                   new Vector2(0.749206f, 0.083333f),
                   new Vector2(0.688608f, 1.000000f),
                   new Vector2(0.740153f, 0.583333f),
                   new Vector2(0.769318f, 0.750000f),
                   new Vector2(0.740002f, 0.833333f),
                   new Vector2(0.771034f, 0.333333f),
                   new Vector2(0.680067f, 0.166667f),
                   new Vector2(0.822917f, 0.500000f),
                   new Vector2(0.739583f, 0.416667f),
                   new Vector2(0.780831f, 0.666667f),
                   new Vector2(0.769303f, 0.916667f),
                   new Vector2(0.762077f, 1.000000f),
                   new Vector2(0.780481f, 0.500000f),
                   new Vector2(0.793247f, 0.583333f),
                   new Vector2(0.800898f, 0.416667f),
                   new Vector2(0.830569f, 0.833333f),
                   new Vector2(0.802653f, 0.083333f),
                   new Vector2(0.763400f, 0.166667f),
                   new Vector2(0.823423f, 0.916667f),
                   new Vector2(0.833304f, 0.000000f),
                   new Vector2(0.762077f, 0.000000f),
                   new Vector2(0.862918f, 0.250000f),
                   new Vector2(0.864583f, 0.500000f),
                   new Vector2(0.882433f, 0.416667f),
                   new Vector2(0.895956f, 0.750000f),
                   new Vector2(0.855747f, 0.083333f),
                   new Vector2(0.843753f, 0.166667f),
                   new Vector2(0.833710f, 0.333333f),
                   new Vector2(0.864583f, 0.583333f),
                   new Vector2(0.916465f, 0.166667f),
                   new Vector2(0.896941f, 0.000000f),
                   new Vector2(0.956946f, 0.250000f),
                   new Vector2(0.903542f, 0.333333f),
                   new Vector2(0.906250f, 0.500000f),
                   new Vector2(0.914062f, 0.833333f),
                   new Vector2(0.886604f, 0.916667f),
                   new Vector2(0.959808f, 1.000000f),
                   new Vector2(0.925230f, 0.583333f),
                   new Vector2(0.908957f, 0.666667f),
                   new Vector2(0.946831f, 0.500000f),
                   new Vector2(0.973687f, 0.916667f),
                   new Vector2(0.896941f, 1.000000f),
                   new Vector2(0.053016f, 0.583333f),
                   new Vector2(0.978373f, 0.583333f),
                   new Vector2(0.988582f, 0.666667f),
                   new Vector2(0.976947f, 0.833333f),
                   new Vector2(0.988234f, 0.166667f),
                   new Vector2(0.987231f, 0.333333f),
                   new Vector2(0.991876f, 0.500000f),
                   new Vector2(0.989583f, 0.750000f),
                   new Vector2(0.990153f, 0.416667f),
                   new Vector2(0.959808f, 0.000000f),
                   new Vector2(1.000000f, 0.000000f),
                   new Vector2(0.989583f, 0.083333f),
                   new Vector2(0.023051f, 0.666667f),
                   new Vector2(0.009067f, 0.916667f),
                   new Vector2(0.000000f, 0.250000f),
                   new Vector2(0.000000f, 0.416667f),
                   new Vector2(0.011502f, 0.500000f),
                   new Vector2(0.029587f, 1.000000f),
                   new Vector2(0.145962f, 0.833333f),
                   new Vector2(0.014248f, 0.750000f),
                   new Vector2(0.029587f, 0.000000f),
                   new Vector2(0.093750f, 0.500000f),
                   new Vector2(0.092691f, 0.416667f),
                   new Vector2(0.113245f, 1.000000f),
                   new Vector2(0.145863f, 0.500000f),
                   new Vector2(0.113245f, 0.000000f),
                   new Vector2(0.123935f, 0.583333f),
                   new Vector2(0.093746f, 0.666667f),
                   new Vector2(0.114583f, 0.916667f),
                   new Vector2(0.163546f, 0.250000f),
                   new Vector2(0.185099f, 0.333333f),
                   new Vector2(0.154144f, 0.416667f),
                   new Vector2(0.156092f, 0.666667f),
                   new Vector2(0.178016f, 0.083333f),
                   new Vector2(0.227637f, 0.416667f),
                   new Vector2(0.169736f, 0.166667f),
                   new Vector2(0.187536f, 0.583333f),
                   new Vector2(0.184894f, 0.916667f),
                   new Vector2(0.196253f, 0.000000f),
                   new Vector2(0.197917f, 0.500000f),
                   new Vector2(0.210552f, 0.666667f),
                   new Vector2(0.210289f, 0.750000f),
                   new Vector2(0.250034f, 0.916667f),
                   new Vector2(0.240352f, 0.500000f),
                   new Vector2(0.240010f, 0.833333f),
                   new Vector2(0.282336f, 0.500000f),
                   new Vector2(0.196253f, 1.000000f),
                   new Vector2(0.260427f, 0.250000f),
                   new Vector2(0.406252f, 0.833333f),
                   new Vector2(0.258564f, 1.000000f),
                   new Vector2(0.356970f, 0.333333f),
                   new Vector2(0.258564f, 0.000000f),
                   new Vector2(0.279900f, 0.416667f),
                   new Vector2(0.342565f, 0.583333f),
                   new Vector2(0.323686f, 0.500000f),
                   new Vector2(0.331693f, 0.750000f),
                   new Vector2(0.322927f, 0.833333f),
                   new Vector2(0.321578f, 1.000000f),
                   new Vector2(0.395863f, 0.000000f),
                   new Vector2(0.321578f, 0.000000f),
                   new Vector2(0.262538f, 0.583333f),
                   new Vector2(0.284236f, 0.666667f),
                   new Vector2(0.273594f, 0.166667f),
                   new Vector2(0.330729f, 0.416667f),
                   new Vector2(0.364159f, 0.166667f),
                   new Vector2(0.437520f, 0.666667f),
                   new Vector2(0.366149f, 0.250000f),
                   new Vector2(0.425277f, 0.583333f),
                   new Vector2(0.384357f, 0.916667f),
                   new Vector2(0.322917f, 0.916667f),
                   new Vector2(0.396674f, 0.083333f),
                   new Vector2(0.383564f, 0.416667f),
                   new Vector2(0.366436f, 0.500000f),
                   new Vector2(0.448686f, 0.500000f),
                   new Vector2(0.367290f, 0.666667f),
                   new Vector2(0.552083f, 0.000000f),
                   new Vector2(0.446984f, 0.916667f),
                   new Vector2(0.395863f, 1.000000f),
                   new Vector2(0.435970f, 0.416667f),
                   new Vector2(0.498893f, 1.000000f),
                   new Vector2(0.407336f, 0.500000f),
                   new Vector2(0.446831f, 0.000000f),
                   new Vector2(0.457269f, 0.083333f),
                   new Vector2(0.450913f, 0.333333f),
                };

                mesh.RecalculateNormals();
                mesh.RecalculateTangents();
                return mesh;
            }
            public static Mesh GenerateBeamMesh()
            {
                var mesh = new Mesh
                {
                    name = "Massdriver Projectile Beam Mesh"
                };
                mesh.vertices = new Vector3[] {
                   new Vector3(0.200000f,-0.000000f,-0.500000f),
                   new Vector3(0.200000f,-0.000000f,0.500000f),
                   new Vector3(0.196157f,-0.039018f,-0.500000f),
                   new Vector3(0.196157f,-0.039018f,0.500000f),
                   new Vector3(0.184776f,-0.076537f,-0.500000f),
                   new Vector3(0.184776f,-0.076537f,0.500000f),
                   new Vector3(0.166294f,-0.111114f,-0.500000f),
                   new Vector3(0.166294f,-0.111114f,0.500000f),
                   new Vector3(0.141421f,-0.141421f,-0.500000f),
                   new Vector3(0.141421f,-0.141421f,0.500000f),
                   new Vector3(0.111114f,-0.166294f,-0.500000f),
                   new Vector3(0.111114f,-0.166294f,0.500000f),
                   new Vector3(0.076537f,-0.184776f,-0.500000f),
                   new Vector3(0.076537f,-0.184776f,0.500000f),
                   new Vector3(0.039018f,-0.196157f,-0.500000f),
                   new Vector3(0.039018f,-0.196157f,0.500000f),
                   new Vector3(0.000000f,-0.200000f,-0.500000f),
                   new Vector3(-0.000000f,-0.200000f,0.500000f),
                   new Vector3(-0.039018f,-0.196157f,-0.500000f),
                   new Vector3(-0.039018f,-0.196157f,0.500000f),
                   new Vector3(-0.076537f,-0.184776f,-0.500000f),
                   new Vector3(-0.076537f,-0.184776f,0.500000f),
                   new Vector3(-0.111114f,-0.166294f,-0.500000f),
                   new Vector3(-0.111114f,-0.166294f,0.500000f),
                   new Vector3(-0.141421f,-0.141421f,-0.500000f),
                   new Vector3(-0.141421f,-0.141421f,0.500000f),
                   new Vector3(-0.166294f,-0.111114f,-0.500000f),
                   new Vector3(-0.166294f,-0.111114f,0.500000f),
                   new Vector3(-0.184776f,-0.076537f,-0.500000f),
                   new Vector3(-0.184776f,-0.076537f,0.500000f),
                   new Vector3(-0.196157f,-0.039018f,-0.500000f),
                   new Vector3(-0.196157f,-0.039018f,0.500000f),
                   new Vector3(-0.200000f,0.000000f,-0.500000f),
                   new Vector3(-0.200000f,0.000000f,0.500000f),
                   new Vector3(-0.196157f,0.039018f,-0.500000f),
                   new Vector3(-0.196157f,0.039018f,0.500000f),
                   new Vector3(-0.184776f,0.076537f,-0.500000f),
                   new Vector3(-0.184776f,0.076537f,0.500000f),
                   new Vector3(-0.166294f,0.111114f,-0.500000f),
                   new Vector3(-0.166294f,0.111114f,0.500000f),
                   new Vector3(-0.141421f,0.141421f,-0.500000f),
                   new Vector3(-0.141421f,0.141421f,0.500000f),
                   new Vector3(-0.111114f,0.166294f,-0.500000f),
                   new Vector3(-0.111114f,0.166294f,0.500000f),
                   new Vector3(-0.076537f,0.184776f,-0.500000f),
                   new Vector3(-0.076537f,0.184776f,0.500000f),
                   new Vector3(-0.039018f,0.196157f,-0.500000f),
                   new Vector3(-0.039018f,0.196157f,0.500000f),
                   new Vector3(0.000000f,0.200000f,-0.500000f),
                   new Vector3(-0.000000f,0.200000f,0.500000f),
                   new Vector3(0.039018f,0.196157f,-0.500000f),
                   new Vector3(0.039018f,0.196157f,0.500000f),
                   new Vector3(0.076537f,0.184776f,-0.500000f),
                   new Vector3(0.076537f,0.184776f,0.500000f),
                   new Vector3(0.111114f,0.166294f,-0.500000f),
                   new Vector3(0.111114f,0.166294f,0.500000f),
                   new Vector3(0.141421f,0.141421f,-0.500000f),
                   new Vector3(0.141421f,0.141421f,0.500000f),
                   new Vector3(0.166294f,0.111114f,-0.500000f),
                   new Vector3(0.166294f,0.111114f,0.500000f),
                   new Vector3(0.184776f,0.076537f,-0.500000f),
                   new Vector3(0.184776f,0.076537f,0.500000f),
                   new Vector3(0.196157f,0.039018f,-0.500000f),
                   new Vector3(0.196157f,0.039018f,0.500000f),
                };

                mesh.triangles = new int[] {
                    1,2,0,3,4,2,5,6,4,7,8,6,9,10,8,11,12,10,13,14,12,15,16,14,17,18,16,19,20,18,21,22,20,23,24,22,25,26,24,27,28,26,29,30,28,31,32,30,33,34,32,35,36,34,37,38,36,39,40,38,41,42,40,43,44,42,45,46,44,47,48,46,49,50,48,51,52,50,53,54,52,55,56,54,57,58,56,59,60,58,37,21,5,61,62,60,63,0,62,30,46,62,1,3,2,3,5,4,5,7,6,7,9,8,9,11,10,11,13,12,13,15,14,15,17,16,17,19,18,19,21,20,21,23,22,23,25,24,25,27,26,27,29,28,29,31,30,31,33,32,33,35,34,35,37,36,37,39,38,39,41,40,41,43,42,43,45,44,45,47,46,47,49,48,49,51,50,51,53,52,53,55,54,55,57,56,57,59,58,59,61,60,5,3,1,1,63,61,61,59,57,57,55,53,53,51,49,49,47,45,45,43,41,41,39,37,37,35,33,33,31,29,29,27,25,25,23,21,21,19,17,17,15,13,13,11,9,9,7,5,5,1,61,61,57,53,53,49,45,45,41,37,37,33,29,29,25,21,21,17,13,13,9,5,5,61,53,53,45,37,37,29,21,21,13,5,5,53,37,61,63,62,63,1,0,62,0,2,2,4,6,6,8,10,10,12,14,14,16,18,18,20,22,22,24,26,26,28,30,30,32,34,34,36,38,38,40,42,42,44,46,46,48,50,50,52,54,54,56,58,58,60,62,62,2,6,6,10,14,14,18,22,22,26,30,30,34,38,38,42,46,46,50,54,54,58,62,62,6,14,14,22,30,30,38,46,46,54,62,62,14,30,
                };

                mesh.uv = new Vector2[] {
                   new Vector2(0.968750f, 1.000000f),
                   new Vector2(0.968750f, 0.500000f),
                   new Vector2(1.000000f, 0.500000f),
                   new Vector2(0.937500f, 0.500000f),
                   new Vector2(0.937500f, 1.000000f),
                   new Vector2(0.906250f, 0.500000f),
                   new Vector2(0.906250f, 1.000000f),
                   new Vector2(0.875000f, 0.500000f),
                   new Vector2(0.875000f, 1.000000f),
                   new Vector2(0.843750f, 0.500000f),
                   new Vector2(0.843750f, 1.000000f),
                   new Vector2(0.812500f, 0.500000f),
                   new Vector2(0.812500f, 1.000000f),
                   new Vector2(0.781250f, 0.500000f),
                   new Vector2(0.781250f, 1.000000f),
                   new Vector2(0.750000f, 0.500000f),
                   new Vector2(0.750000f, 1.000000f),
                   new Vector2(0.718750f, 0.500000f),
                   new Vector2(0.718750f, 1.000000f),
                   new Vector2(0.687500f, 0.500000f),
                   new Vector2(0.687500f, 1.000000f),
                   new Vector2(0.656250f, 0.500000f),
                   new Vector2(0.656250f, 1.000000f),
                   new Vector2(0.625000f, 0.500000f),
                   new Vector2(0.625000f, 1.000000f),
                   new Vector2(0.593750f, 0.500000f),
                   new Vector2(0.593750f, 1.000000f),
                   new Vector2(0.562500f, 0.500000f),
                   new Vector2(0.562500f, 1.000000f),
                   new Vector2(0.531250f, 0.500000f),
                   new Vector2(0.531250f, 1.000000f),
                   new Vector2(0.500000f, 0.500000f),
                   new Vector2(0.500000f, 1.000000f),
                   new Vector2(0.468750f, 0.500000f),
                   new Vector2(0.468750f, 1.000000f),
                   new Vector2(0.437500f, 0.500000f),
                   new Vector2(0.437500f, 1.000000f),
                   new Vector2(0.406250f, 0.500000f),
                   new Vector2(0.406250f, 1.000000f),
                   new Vector2(0.375000f, 0.500000f),
                   new Vector2(0.375000f, 1.000000f),
                   new Vector2(0.343750f, 0.500000f),
                   new Vector2(0.343750f, 1.000000f),
                   new Vector2(0.312500f, 0.500000f),
                   new Vector2(0.312500f, 1.000000f),
                   new Vector2(0.281250f, 0.500000f),
                   new Vector2(0.281250f, 1.000000f),
                   new Vector2(0.250000f, 0.500000f),
                   new Vector2(0.250000f, 1.000000f),
                   new Vector2(0.218750f, 0.500000f),
                   new Vector2(0.218750f, 1.000000f),
                   new Vector2(0.187500f, 0.500000f),
                   new Vector2(0.187500f, 1.000000f),
                   new Vector2(0.156250f, 0.500000f),
                   new Vector2(0.156250f, 1.000000f),
                   new Vector2(0.125000f, 0.500000f),
                   new Vector2(0.125000f, 1.000000f),
                   new Vector2(0.093750f, 0.500000f),
                   new Vector2(0.093750f, 1.000000f),
                   new Vector2(0.062500f, 0.500000f),
                   new Vector2(0.158156f, 0.028269f),
                   new Vector2(0.031250f, 0.500000f),
                   new Vector2(0.031250f, 1.000000f),
                   new Vector2(0.000000f, 0.500000f),
                };

                mesh.RecalculateNormals();
                mesh.RecalculateTangents();
                return mesh;
            }
            public static Mesh GenerateHaloMesh()
            {
                var mesh = new Mesh
                {
                    name = "Massdriver Projectile Halo Mesh"
                };
                mesh.vertices = new Vector3[] {
                   new Vector3(0.200000f,-0.000000f,-0.500000f),
                   new Vector3(0.200000f,-0.000000f,0.500000f),
                   new Vector3(0.196157f,-0.039018f,-0.500000f),
                   new Vector3(0.196157f,-0.039018f,0.500000f),
                   new Vector3(0.184776f,-0.076537f,-0.500000f),
                   new Vector3(0.184776f,-0.076537f,0.500000f),
                   new Vector3(0.166294f,-0.111114f,-0.500000f),
                   new Vector3(0.166294f,-0.111114f,0.500000f),
                   new Vector3(0.141421f,-0.141421f,-0.500000f),
                   new Vector3(0.141421f,-0.141421f,0.500000f),
                   new Vector3(0.111114f,-0.166294f,-0.500000f),
                   new Vector3(0.111114f,-0.166294f,0.500000f),
                   new Vector3(0.076537f,-0.184776f,-0.500000f),
                   new Vector3(0.076537f,-0.184776f,0.500000f),
                   new Vector3(0.039018f,-0.196157f,-0.500000f),
                   new Vector3(0.039018f,-0.196157f,0.500000f),
                   new Vector3(0.000000f,-0.200000f,-0.500000f),
                   new Vector3(-0.000000f,-0.200000f,0.500000f),
                   new Vector3(-0.039018f,-0.196157f,-0.500000f),
                   new Vector3(-0.039018f,-0.196157f,0.500000f),
                   new Vector3(-0.076537f,-0.184776f,-0.500000f),
                   new Vector3(-0.076537f,-0.184776f,0.500000f),
                   new Vector3(-0.111114f,-0.166294f,-0.500000f),
                   new Vector3(-0.111114f,-0.166294f,0.500000f),
                   new Vector3(-0.141421f,-0.141421f,-0.500000f),
                   new Vector3(-0.141421f,-0.141421f,0.500000f),
                   new Vector3(-0.166294f,-0.111114f,-0.500000f),
                   new Vector3(-0.166294f,-0.111114f,0.500000f),
                   new Vector3(-0.184776f,-0.076537f,-0.500000f),
                   new Vector3(-0.184776f,-0.076537f,0.500000f),
                   new Vector3(-0.196157f,-0.039018f,-0.500000f),
                   new Vector3(-0.196157f,-0.039018f,0.500000f),
                   new Vector3(-0.200000f,0.000000f,-0.500000f),
                   new Vector3(-0.200000f,0.000000f,0.500000f),
                   new Vector3(-0.196157f,0.039018f,-0.500000f),
                   new Vector3(-0.196157f,0.039018f,0.500000f),
                   new Vector3(-0.184776f,0.076537f,-0.500000f),
                   new Vector3(-0.184776f,0.076537f,0.500000f),
                   new Vector3(-0.166294f,0.111114f,-0.500000f),
                   new Vector3(-0.166294f,0.111114f,0.500000f),
                   new Vector3(-0.141421f,0.141421f,-0.500000f),
                   new Vector3(-0.141421f,0.141421f,0.500000f),
                   new Vector3(-0.111114f,0.166294f,-0.500000f),
                   new Vector3(-0.111114f,0.166294f,0.500000f),
                   new Vector3(-0.076537f,0.184776f,-0.500000f),
                   new Vector3(-0.076537f,0.184776f,0.500000f),
                   new Vector3(-0.039018f,0.196157f,-0.500000f),
                   new Vector3(-0.039018f,0.196157f,0.500000f),
                   new Vector3(0.000000f,0.200000f,-0.500000f),
                   new Vector3(-0.000000f,0.200000f,0.500000f),
                   new Vector3(0.039018f,0.196157f,-0.500000f),
                   new Vector3(0.039018f,0.196157f,0.500000f),
                   new Vector3(0.076537f,0.184776f,-0.500000f),
                   new Vector3(0.076537f,0.184776f,0.500000f),
                   new Vector3(0.111114f,0.166294f,-0.500000f),
                   new Vector3(0.111114f,0.166294f,0.500000f),
                   new Vector3(0.141421f,0.141421f,-0.500000f),
                   new Vector3(0.141421f,0.141421f,0.500000f),
                   new Vector3(0.166294f,0.111114f,-0.500000f),
                   new Vector3(0.166294f,0.111114f,0.500000f),
                   new Vector3(0.184776f,0.076537f,-0.500000f),
                   new Vector3(0.184776f,0.076537f,0.500000f),
                   new Vector3(0.196157f,0.039018f,-0.500000f),
                   new Vector3(0.196157f,0.039018f,0.500000f),
                };

                mesh.triangles = new int[] {
                    1,2,0,3,4,2,5,6,4,7,8,6,9,10,8,11,12,10,13,14,12,15,16,14,17,18,16,19,20,18,21,22,20,23,24,22,25,26,24,27,28,26,29,30,28,31,32,30,33,34,32,35,36,34,37,38,36,39,40,38,41,42,40,43,44,42,45,46,44,47,48,46,49,50,48,51,52,50,53,54,52,55,56,54,57,58,56,59,60,58,37,21,5,61,62,60,63,0,62,30,46,62,1,3,2,3,5,4,5,7,6,7,9,8,9,11,10,11,13,12,13,15,14,15,17,16,17,19,18,19,21,20,21,23,22,23,25,24,25,27,26,27,29,28,29,31,30,31,33,32,33,35,34,35,37,36,37,39,38,39,41,40,41,43,42,43,45,44,45,47,46,47,49,48,49,51,50,51,53,52,53,55,54,55,57,56,57,59,58,59,61,60,5,3,1,1,63,61,61,59,57,57,55,53,53,51,49,49,47,45,45,43,41,41,39,37,37,35,33,33,31,29,29,27,25,25,23,21,21,19,17,17,15,13,13,11,9,9,7,5,5,1,61,61,57,53,53,49,45,45,41,37,37,33,29,29,25,21,21,17,13,13,9,5,5,61,53,53,45,37,37,29,21,21,13,5,5,53,37,61,63,62,63,1,0,62,0,2,2,4,6,6,8,10,10,12,14,14,16,18,18,20,22,22,24,26,26,28,30,30,32,34,34,36,38,38,40,42,42,44,46,46,48,50,50,52,54,54,56,58,58,60,62,62,2,6,6,10,14,14,18,22,22,26,30,30,34,38,38,42,46,46,50,54,54,58,62,62,6,14,14,22,30,30,38,46,46,54,62,62,14,30,
                };

                mesh.uv = new Vector2[] {
                   new Vector2(0.968750f, 1.000000f),
                   new Vector2(0.968750f, 0.500000f),
                   new Vector2(1.000000f, 0.500000f),
                   new Vector2(0.937500f, 0.500000f),
                   new Vector2(0.937500f, 1.000000f),
                   new Vector2(0.906250f, 0.500000f),
                   new Vector2(0.906250f, 1.000000f),
                   new Vector2(0.875000f, 0.500000f),
                   new Vector2(0.875000f, 1.000000f),
                   new Vector2(0.843750f, 0.500000f),
                   new Vector2(0.843750f, 1.000000f),
                   new Vector2(0.812500f, 0.500000f),
                   new Vector2(0.812500f, 1.000000f),
                   new Vector2(0.781250f, 0.500000f),
                   new Vector2(0.781250f, 1.000000f),
                   new Vector2(0.750000f, 0.500000f),
                   new Vector2(0.750000f, 1.000000f),
                   new Vector2(0.718750f, 0.500000f),
                   new Vector2(0.718750f, 1.000000f),
                   new Vector2(0.687500f, 0.500000f),
                   new Vector2(0.687500f, 1.000000f),
                   new Vector2(0.656250f, 0.500000f),
                   new Vector2(0.656250f, 1.000000f),
                   new Vector2(0.625000f, 0.500000f),
                   new Vector2(0.625000f, 1.000000f),
                   new Vector2(0.593750f, 0.500000f),
                   new Vector2(0.593750f, 1.000000f),
                   new Vector2(0.562500f, 0.500000f),
                   new Vector2(0.562500f, 1.000000f),
                   new Vector2(0.531250f, 0.500000f),
                   new Vector2(0.531250f, 1.000000f),
                   new Vector2(0.500000f, 0.500000f),
                   new Vector2(0.500000f, 1.000000f),
                   new Vector2(0.468750f, 0.500000f),
                   new Vector2(0.468750f, 1.000000f),
                   new Vector2(0.437500f, 0.500000f),
                   new Vector2(0.437500f, 1.000000f),
                   new Vector2(0.406250f, 0.500000f),
                   new Vector2(0.406250f, 1.000000f),
                   new Vector2(0.375000f, 0.500000f),
                   new Vector2(0.375000f, 1.000000f),
                   new Vector2(0.343750f, 0.500000f),
                   new Vector2(0.343750f, 1.000000f),
                   new Vector2(0.312500f, 0.500000f),
                   new Vector2(0.312500f, 1.000000f),
                   new Vector2(0.281250f, 0.500000f),
                   new Vector2(0.281250f, 1.000000f),
                   new Vector2(0.250000f, 0.500000f),
                   new Vector2(0.250000f, 1.000000f),
                   new Vector2(0.218750f, 0.500000f),
                   new Vector2(0.218750f, 1.000000f),
                   new Vector2(0.187500f, 0.500000f),
                   new Vector2(0.187500f, 1.000000f),
                   new Vector2(0.156250f, 0.500000f),
                   new Vector2(0.156250f, 1.000000f),
                   new Vector2(0.125000f, 0.500000f),
                   new Vector2(0.125000f, 1.000000f),
                   new Vector2(0.093750f, 0.500000f),
                   new Vector2(0.093750f, 1.000000f),
                   new Vector2(0.062500f, 0.500000f),
                   new Vector2(0.158156f, 0.028269f),
                   new Vector2(0.031250f, 0.500000f),
                   new Vector2(0.031250f, 1.000000f),
                   new Vector2(0.000000f, 0.500000f),
                };


                mesh.RecalculateNormals();
                mesh.RecalculateTangents();
                return mesh;
            }

        }







        private static AudioSpeakerMode speaker_mode;

        internal static void MenuManagerApplySpeakerModePrefix()
        {
            speaker_mode = AudioSettings.speakerMode;
        }

        internal static void MenuManagerApplySpeakerModePostfix()
        {
            if (speaker_mode != AudioSettings.speakerMode)
                ReloadSoundEffects();
        }

        private static string sound_effect_directory = "";
        private static bool sound_effects_loaded = false;

        // the clips load the first time an instareap match needs them - never at startup
        public static void EnsureSoundEffects()
        {
            if (!sound_effects_loaded)
            {
                sound_effects_loaded = true;
                ReloadSoundEffects();
            }
        }

        // recreates already-loaded clips, so a speaker mode change or audio reset can rebuild
        // them; a player who never entered an instareap match keeps an untouched disk
        public static void ReloadSoundEffects()
        {
            if (!sound_effects_loaded || GameplayManager.IsDedicatedServer())
                return;

            try
            {
                if (String.IsNullOrEmpty(sound_effect_directory))
                {
                    sound_effect_directory = Path.Combine(Application.persistentDataPath, "SoundEffects");
                    if (!Directory.Exists(sound_effect_directory))
                    {
                        Debug.Log("Did not find a directory for soundeffects, creating one at: " + sound_effect_directory);
                        Directory.CreateDirectory(sound_effect_directory);
                    }
                }

                md_fire_audio = LoadSoundEffect("MDfireB.wav", GetMDFireAudioAsBytes());
                md_zoom_audio = LoadSoundEffect("MDzoomtestB.wav", GetMDZoomAudioAsBytes());
                md_indicator_audio = LoadSoundEffect("MDindicator.wav", GetMDindicatorAudioAsBytes());
            }
            catch (IOException ex)
            {
                Debug.LogFormat("INSTAREAP: cannot read or write sound effects in {0}: {1}", sound_effect_directory, ex.Message);
            }
            catch (UnauthorizedAccessException ex)
            {
                Debug.LogFormat("INSTAREAP: no permission for sound effects in {0}: {1}", sound_effect_directory, ex.Message);
            }
        }

        // writes the bundled default on first run, then reads back whatever is on disk, so a
        // player can swap in their own file
        private static AudioClip LoadSoundEffect(string filename, byte[] bundledDefault)
        {
            string path = Path.Combine(sound_effect_directory, filename);
            if (!File.Exists(path))
                File.WriteAllBytes(path, bundledDefault);

            return DecodeWav(File.ReadAllBytes(path), filename);
        }

        // decodes a 16 bit pcm riff/wave file; returns null and logs if the bytes are not one.
        // WWW would also read ogg, but it only reports completion per frame and the one caller
        // runs outside the frame loop, where waiting on it spins the main thread.
        private static AudioClip DecodeWav(byte[] wav, string name)
        {
            if (wav.Length < 12 || Encoding.ASCII.GetString(wav, 0, 4) != "RIFF" || Encoding.ASCII.GetString(wav, 8, 4) != "WAVE")
            {
                Debug.LogFormat("INSTAREAP {0}: not a riff/wave file", name);
                return null;
            }

            int channels = 0;
            int sampleRate = 0;
            int bitsPerSample = 0;
            int chunkStart = 12;
            while (chunkStart + 8 <= wav.Length)
            {
                string chunkId = Encoding.ASCII.GetString(wav, chunkStart, 4);
                int chunkSize = BitConverter.ToInt32(wav, chunkStart + 4);
                int body = chunkStart + 8;
                // the file is user-swappable: a bad size must not stall or overrun the scan
                if (chunkSize <= 0 || chunkSize > wav.Length - body)
                {
                    Debug.LogFormat("INSTAREAP {0}: chunk {1} with size {2} does not fit the file", name, chunkId, chunkSize);
                    return null;
                }

                if (chunkId == "fmt " && body + 16 <= wav.Length)
                {
                    channels = BitConverter.ToInt16(wav, body + 2);
                    sampleRate = BitConverter.ToInt32(wav, body + 4);
                    bitsPerSample = BitConverter.ToInt16(wav, body + 14);
                }
                else if (chunkId == "data")
                {
                    if (bitsPerSample != 16 || channels < 1)
                    {
                        Debug.LogFormat("INSTAREAP {0}: expected 16 bit pcm, got {1} bit over {2} channels", name, bitsPerSample, channels);
                        return null;
                    }

                    int sampleCount = chunkSize / 2;
                    float[] samples = new float[sampleCount];
                    for (int i = 0; i < sampleCount; i++)
                        samples[i] = BitConverter.ToInt16(wav, body + i * 2) / 32768f;

                    AudioClip clip = AudioClip.Create(name, sampleCount / channels, channels, sampleRate, false);
                    clip.SetData(samples, 0);
                    return clip;
                }

                chunkStart = body + chunkSize + (chunkSize & 1);    // chunks are word aligned
            }

            Debug.LogFormat("INSTAREAP {0}: no data chunk", name);
            return null;
        }

        // Instareap overrides the player's screenshake setting for the duration of Update,
        // because the massdriver's own shake is instareap's main feedback for firing.
        private static int option_screenshake;

        internal static void PlayerShipUpdatePrefix()
        {
            if (!IsActive)
                return;

            option_screenshake = MenuManager.opt_hud_shake;
            MenuManager.opt_hud_shake = 2;
        }

        internal static void PlayerShipUpdatePostfix(PlayerShip __instance)
        {
            if (!IsActive)
                return;

            MenuManager.opt_hud_shake = option_screenshake;

            if (__instance.isLocalPlayer)
                ShakeCamera(__instance);
        }

        // Descent 3's firing shake is the player object's own orientation, jittered fresh
        // every rendered frame on pitch, yaw and roll alike and restored before the next one
        // (damage.cpp:1436). Overload reaches the same place through c_cam_controller, which
        // PlayerShip.Update has just finished writing, and its camera_shake is in degrees
        // about the same three ship axes, so nothing has to fight the engine for the camera.
        private static void ShakeCamera(PlayerShip ship)
        {
            if (fire_shake_magnitude <= 0f || ship.c_cam_controller == null)
                return;

            Quaternion rotation = ship.c_transform_rotation;
            ship.c_cam_controller.rotation =
                Quaternion.AngleAxis(ShakeAngle(), rotation * Vector3.up) *
                Quaternion.AngleAxis(ShakeAngle(), rotation * Vector3.right) *
                Quaternion.AngleAxis(ShakeAngle(), rotation * Vector3.forward) *
                ship.c_cam_controller.rotation;

            fire_shake_magnitude = Mathf.Max(0f, fire_shake_magnitude - Time.deltaTime * MD_SHAKE_DECAY);
        }

        // (rand() % 5 - 2) * magnitude, in D3 angle units
        private static float ShakeAngle()
        {
            return (UnityEngine.Random.Range(0, 5) - 2) * fire_shake_magnitude * D3_ANGLE_TO_DEGREES;
        }

        // The kill is applied with an overkill 999 so armour and charge scaling can never leave
        // a victim alive, but the server broadcasts that raw number and RpcApplyDamageEffects
        // feeds it unclamped into the camera shake's intensity AND its falloff time - a ~50x
        // shake lasting tens of seconds. It is invisible while dead (the death camera is
        // detached from the transform the shake is applied to) and lands whole on the respawn.
        // 24 is the engine's own ceiling: it is where the two hit cues in the same method
        // saturate.
        internal static void PlayerShipRpcApplyDamageEffectsPrefix(ref float damage)
        {
            if (IsActive)
                damage = Mathf.Min(damage, 24f);
        }

        internal static void PlayerShipUpdateCurrentWeaponNamePostfix(Player __instance)
        {
            if (!IsActive)
                return;

            __instance.CurrentWeaponName = "MASSDRIVER";
        }

        // The massdriver is not one of the eight weapons, so the engine's marks are suppressed
        // (WeaponType.NUM hits no case in its switch) and replaced by three strokes that fill
        // from their outer ends inwards as the cooldown runs out - the same two colours every
        // other refire indicator uses, the dim one giving way to the bright one.
        private const float STROKE_INNER_RADIUS = 4f;
        private const float STROKE_OUTER_RADIUS = 25f;

        // right, down, left - the engine's reticle convention, NOT the usual maths one:
        // UI +y points down and outward is (sin a, -cos a), so 0 is UP and a runs
        // CLOCKWISE. Up is left clear for the aim line.
        private static readonly float[] STROKE_ANGLES = { 1.5707964f, 3.1415927f, 4.712389f };

        internal static void UIElementDrawHUDWeaponReticlePrefix(ref WeaponType wt)
        {
            if (IsActive)
                wt = WeaponType.NUM;
        }

        internal static void UIElementDrawHUDWeaponReticlePostfix(UIElement __instance, Vector2 pos)
        {
            if (!IsActive)
                return;

            // the engine's weapon marks fade out with m_boost_ui_fade because no weapon
            // can be fired while boosting; the massdriver can, so its cooldown has to stay
            // readable through a boost. Global HUD fades still apply.
            float alpha = __instance.m_alpha;
            float charged = Mathf.Clamp01(1f - massdriver_refire_time / CooldownTime);
            for (int i = 0; i < STROKE_ANGLES.Length; i++)
            {
                float angle = STROKE_ANGLES[i];
                DrawStroke(pos, angle, STROKE_INNER_RADIUS, STROKE_OUTER_RADIUS, UIManager.m_col_ub1, alpha);
                DrawStroke(pos, angle, Mathf.Lerp(STROKE_OUTER_RADIUS, STROKE_INNER_RADIUS, charged),
                    STROKE_OUTER_RADIUS, UIManager.m_col_ui0, alpha);
            }
        }

        static void DrawStroke(Vector2 center, float angle, float inner_radius, float outer_radius, Color color, float alpha)
        {
            Vector2 outward = new Vector2(Mathf.Sin(angle), 0f - Mathf.Cos(angle));
            Vector2 middle = center + outward * ((inner_radius + outer_radius) * 0.5f);
            UIManager.DrawQuadUIRotated(middle, (outer_radius - inner_radius) * 0.5f, 2f, angle + Mathf.PI * 0.5f,
                color, alpha, 11);
        }

        // No missiles in instareap, so the diamonds the engine parks around the crosshair for
        // the selected one have nothing to indicate.
        internal static bool UIElementDrawHUDMissileReticlePrefix()
        {
            return !IsActive;
        }



        public static byte[] GetMDindicatorAudioAsBytes()
        {
byte[] mdindicator_bytes = {82,73,70,70,142,87,0,0,87,65,86,69,102,109,116,32,16,0,0,0,1,0,1,0,34,86,0,0,68,172,0,0,2,0,16,0,100,97,116,97,212,86,0,0,74,254,144,255,93,
255,110,255,123,0,5,1,183,2,14,5,36,5,177,2,32,3,104,4,182,4,251,255,253,254,154,255,49,0,133,0,172,254,243,251,118,250,226,250,72,251,238,251,5,253,202,255,184,0,227,
1,162,0,249,0,230,3,250,1,116,255,51,252,156,253,13,255,236,251,118,251,138,251,211,251,135,253,51,255,172,0,192,1,116,1,114,0,144,254,138,0,217,1,232,0,185,4,106,1,9,
255,40,0,56,255,30,253,251,248,49,249,131,252,82,255,211,0,172,3,37,5,111,7,151,7,239,7,182,7,165,1,97,0,187,255,72,0,56,1,84,254,71,1,51,0,95,255,111,253,101,
254,187,252,172,252,204,252,42,254,55,253,246,252,218,254,29,1,89,0,12,248,250,245,63,252,104,0,20,1,228,254,95,1,251,1,202,255,190,255,131,255,72,0,18,0,142,253,191,250,91,
254,171,254,96,254,87,0,228,255,247,2,227,1,72,2,92,6,77,8,216,9,164,6,83,11,237,7,135,214,169,192,226,210,179,251,131,41,67,24,18,2,101,233,10,238,6,247,96,26,21,
34,172,2,121,243,107,234,145,214,97,237,214,240,150,236,146,236,185,222,151,226,219,2,251,255,85,22,10,17,26,26,23,10,186,10,46,236,163,0,154,228,3,12,101,21,92,33,26,251,122,
241,166,200,74,200,247,231,107,8,7,28,181,38,63,252,213,250,40,240,227,2,176,25,70,28,117,2,8,248,187,246,70,247,223,239,46,252,148,226,7,240,41,254,193,241,252,240,93,245,140,
249,0,29,159,31,186,16,0,2,79,226,85,235,200,5,191,16,222,13,41,250,100,243,120,252,180,20,69,8,222,2,137,9,239,17,27,38,162,29,94,2,190,245,71,254,157,252,3,254,249,
13,50,253,67,0,105,242,45,18,197,14,169,45,14,4,172,37,121,12,71,24,214,29,167,227,73,220,167,25,58,248,31,55,49,22,86,236,110,218,47,22,166,218,236,254,34,13,231,19,74,
42,28,10,100,2,159,247,60,17,210,224,8,222,212,255,126,249,29,34,217,26,184,14,200,8,220,234,93,3,38,250,185,231,187,240,135,255,95,8,41,27,63,254,57,236,98,2,255,17,243,
233,118,22,244,53,7,58,16,56,208,6,174,244,119,224,70,246,120,219,152,248,156,3,197,17,229,43,87,15,243,0,86,21,30,11,156,248,226,3,246,255,60,20,159,12,244,7,175,237,209,
238,40,250,169,0,126,240,13,244,38,10,250,32,86,63,178,60,228,28,43,12,177,25,213,10,16,10,253,12,134,11,210,11,62,248,157,220,9,206,221,237,194,250,160,5,56,29,154,27,190,
53,187,38,70,34,35,26,224,10,184,13,138,45,135,22,123,249,153,229,2,221,62,236,214,5,141,19,24,16,114,40,148,17,247,13,35,10,239,14,193,53,46,52,49,18,164,246,140,239,155,
247,150,24,129,31,201,29,28,38,100,23,63,254,213,229,90,245,29,15,205,32,130,27,136,250,46,233,41,233,95,246,251,7,73,14,47,18,217,27,58,21,19,16,166,2,44,0,225,245,19,
251,49,241,30,234,126,238,113,236,135,253,189,2,2,5,117,13,37,20,17,21,113,2,91,254,80,243,146,255,51,5,167,248,38,242,237,239,220,242,225,248,161,251,83,4,204,253,95,246,59,
243,96,237,21,240,111,239,60,249,76,247,2,246,108,251,90,244,141,240,62,238,99,233,227,235,212,233,148,247,81,247,19,242,200,244,110,6,40,2,123,244,188,241,197,240,56,246,155,252,177,
245,70,240,201,230,229,245,177,252,164,12,9,6,224,2,231,247,119,253,171,250,155,243,86,227,24,211,30,215,188,234,23,252,124,0,194,244,174,237,160,237,248,255,5,21,119,12,57,245,121,
231,126,218,21,227,177,221,136,219,129,221,124,236,126,251,31,2,213,250,208,234,250,232,33,253,85,18,207,7,169,251,44,247,15,237,191,243,31,241,177,244,155,236,57,235,83,251,29,238,14,
248,149,7,224,245,130,1,34,4,184,246,71,239,73,247,58,245,217,235,160,3,69,253,157,248,245,243,82,244,245,238,219,232,90,236,168,243,161,244,189,250,56,255,99,232,129,241,77,216,127,
0,176,250,44,235,64,3,24,4,63,248,144,247,196,227,213,233,242,0,134,238,179,250,96,245,201,241,235,235,247,223,135,234,244,228,194,232,207,230,114,221,141,228,231,253,231,11,222,254,126,
1,106,236,84,240,108,235,53,234,111,237,30,235,96,237,167,224,187,218,67,235,8,231,132,241,243,242,230,235,185,237,16,242,103,228,106,237,173,231,4,231,141,237,52,240,157,239,136,236,193,
7,234,249,167,234,35,238,226,249,60,205,239,234,63,12,50,230,106,1,250,237,98,224,128,3,248,248,74,4,107,242,107,249,11,2,119,254,137,238,111,213,88,252,17,5,95,4,214,252,67,
249,226,238,14,3,165,0,43,248,114,247,184,10,193,20,18,25,127,25,109,245,193,239,73,5,169,2,39,253,2,0,58,9,108,254,124,13,200,235,183,12,53,0,105,2,14,26,241,35,164,
8,152,15,250,41,206,36,101,29,50,22,40,20,12,26,76,23,180,16,92,21,222,10,242,0,203,23,139,14,193,14,221,23,201,17,6,18,154,17,183,27,91,29,124,28,161,16,240,31,97,
32,38,48,21,48,238,34,89,39,91,28,142,22,252,24,222,34,37,37,110,24,222,38,39,29,83,27,217,27,247,18,185,29,211,22,68,37,36,41,50,21,54,42,74,29,153,42,196,34,55,
22,20,255,163,6,52,4,226,4,172,11,218,17,181,22,12,27,121,21,79,19,7,11,53,17,45,30,59,17,241,23,57,19,230,16,223,9,241,18,178,21,90,22,3,28,36,20,254,13,29,
9,131,7,239,20,108,21,125,23,148,17,12,13,187,14,41,26,95,21,251,13,128,19,79,18,174,8,189,22,125,13,214,11,120,10,45,16,253,7,44,2,66,20,55,17,214,19,176,23,14,
16,208,10,227,13,195,4,172,3,64,29,104,8,156,7,217,39,91,19,11,11,58,13,193,3,248,252,55,20,249,24,246,7,199,12,171,8,167,1,74,30,151,12,175,5,35,16,20,10,10,
23,237,10,215,254,41,6,211,27,218,23,155,11,128,15,97,1,189,8,193,22,4,23,37,9,171,254,138,255,127,5,83,12,210,7,161,15,117,13,177,9,214,15,203,14,20,8,236,9,225,
12,134,254,51,245,136,1,178,6,96,242,165,250,220,255,26,238,118,14,207,26,207,20,151,247,174,241,226,231,142,23,104,225,36,231,174,37,131,228,102,241,161,6,226,248,249,237,50,235,114,
8,238,21,124,18,33,18,180,19,61,229,115,20,1,243,143,10,216,212,138,208,225,231,103,231,79,1,153,6,178,12,249,25,67,21,232,254,201,28,198,4,47,10,179,38,104,51,91,18,198,
0,231,236,99,220,11,212,136,205,251,206,161,194,255,208,234,213,136,204,37,232,83,20,79,45,1,43,179,39,26,36,151,29,132,17,248,18,167,246,14,213,136,217,62,210,93,197,69,203,1,
201,250,222,248,240,48,238,251,10,79,28,28,38,202,31,222,6,0,8,117,1,116,238,172,247,78,240,218,212,118,210,8,199,240,204,180,229,37,241,54,13,119,29,119,32,31,15,221,3,161,
238,35,241,140,240,1,1,125,8,197,6,182,246,80,232,132,204,56,201,128,215,33,251,236,25,193,41,100,22,243,252,164,242,252,234,170,237,79,246,78,252,149,9,12,7,40,255,113,242,125,
245,115,247,13,235,232,231,94,223,76,228,80,242,149,241,253,241,92,249,77,3,24,21,122,22,134,26,123,35,92,21,136,253,62,231,23,206,130,197,15,216,10,240,132,247,118,254,28,8,35,
7,114,0,70,2,66,4,79,251,112,252,189,250,87,247,132,242,220,232,94,232,211,231,65,242,228,245,238,255,39,12,211,3,86,232,90,215,38,219,199,241,107,4,123,12,197,255,152,237,203,
228,70,230,138,232,66,246,83,2,27,7,98,2,180,237,175,215,88,218,182,217,137,223,27,221,228,235,116,238,177,251,26,1,83,244,25,241,22,3,163,255,109,243,159,236,186,228,82,223,84,
219,215,224,239,224,125,226,49,235,118,245,82,247,111,244,138,240,114,247,248,4,211,4,52,1,1,249,39,239,184,232,16,212,39,215,179,218,255,224,31,231,211,238,174,230,47,244,218,249,155,
238,237,238,150,238,42,235,233,249,232,251,172,250,155,252,236,244,51,222,89,240,231,247,240,241,172,252,136,235,196,233,162,239,113,227,143,229,185,12,2,3,101,255,208,248,3,0,89,5,16,
252,172,255,91,246,109,239,181,241,125,225,190,231,63,250,21,249,212,240,106,2,247,4,81,243,249,232,123,251,34,12,206,4,204,9,52,3,40,255,57,244,214,240,95,236,81,251,148,5,37,
5,193,253,231,13,119,12,128,22,82,24,97,10,173,251,124,251,37,233,162,225,172,246,187,252,105,246,122,6,207,255,222,241,158,25,160,11,77,33,29,30,199,13,5,15,221,31,236,240,60,
247,161,14,120,211,11,42,103,33,1,236,62,249,174,35,65,229,110,7,73,46,45,251,217,235,66,9,193,7,243,43,249,6,161,252,222,4,226,248,158,36,44,245,144,25,169,233,158,61,251,
235,31,1,121,21,67,250,10,254,100,31,105,0,232,10,194,63,145,1,9,27,9,24,165,25,12,13,130,12,7,242,98,15,32,31,24,215,57,19,107,63,125,29,99,251,252,0,130,33,233,
25,5,37,133,62,144,21,82,246,237,7,95,40,240,49,168,29,136,7,211,253,15,12,126,30,107,21,225,21,200,28,84,46,192,34,40,18,179,13,91,26,149,41,179,4,27,16,153,56,112,
17,158,6,190,255,1,3,226,238,127,22,14,24,67,42,200,32,112,13,59,5,208,8,252,3,74,13,105,242,68,19,150,21,179,46,222,21,158,34,155,18,112,22,121,6,76,243,244,8,23,
10,195,227,137,1,200,243,240,10,132,1,12,3,189,22,17,20,151,20,243,13,193,36,90,14,97,1,246,6,23,250,209,6,110,248,55,252,185,19,54,12,0,248,44,227,198,225,95,239,145,
237,201,240,79,15,180,58,149,49,230,43,220,34,245,1,114,3,106,248,75,237,159,251,0,252,100,238,210,235,104,248,140,245,63,239,64,0,16,243,50,17,84,247,184,11,169,30,59,248,219,
8,208,4,22,248,225,237,46,5,92,9,135,3,89,3,149,245,44,240,205,222,73,247,66,230,202,243,134,230,41,255,199,255,45,3,156,10,81,255,77,13,142,253,54,243,235,232,67,254,36,
235,211,225,5,242,218,230,89,5,117,240,64,230,224,219,205,231,99,253,174,34,184,17,65,246,70,243,13,247,234,244,181,228,215,233,222,6,134,207,174,226,79,239,119,236,116,222,12,250,239,
227,158,236,213,9,99,1,222,234,73,3,117,9,196,208,193,205,241,227,198,238,86,252,104,23,34,236,116,247,154,243,209,241,183,6,254,255,93,250,49,9,227,6,174,230,126,233,121,253,234,
227,172,232,175,229,162,225,139,250,241,30,214,2,32,6,99,53,143,58,207,13,59,22,164,10,30,248,31,28,96,246,196,227,229,255,145,237,56,234,111,32,32,64,134,13,100,6,124,25,50,
43,241,8,14,17,22,12,115,6,246,27,92,250,69,248,136,7,253,0,8,2,31,33,79,21,253,30,105,19,194,32,81,38,147,38,32,64,249,40,82,10,74,17,212,22,178,7,225,247,156,
34,104,7,107,3,184,16,175,35,25,36,169,0,218,18,11,13,30,64,104,41,150,7,182,26,143,33,222,42,121,17,168,9,246,4,227,10,32,19,237,34,201,18,148,10,184,23,114,32,91,
15,131,21,5,21,42,39,3,51,29,45,22,34,153,16,253,22,65,30,120,32,155,8,251,4,116,25,39,18,162,6,188,6,254,0,47,25,148,20,166,14,192,2,66,252,91,250,133,232,94,
246,215,1,248,254,226,243,32,4,100,19,219,23,99,15,54,13,237,12,36,21,15,27,101,22,35,15,78,3,157,246,202,254,84,6,105,1,109,8,236,9,87,12,12,12,16,9,52,1,88,
238,126,244,68,241,232,7,225,239,189,234,156,212,240,222,242,219,197,241,222,245,87,247,201,243,202,231,93,238,223,239,198,239,41,254,174,9,121,9,178,2,198,2,198,234,194,231,95,231,125,
233,8,230,211,227,125,213,9,211,164,209,138,233,45,251,147,13,152,14,30,2,105,252,252,239,7,231,199,230,131,242,234,222,28,218,223,220,95,251,104,232,249,215,139,226,141,236,40,213,205,
232,104,224,95,250,234,243,195,249,194,242,177,10,169,251,3,230,31,0,181,253,47,209,63,192,47,221,89,243,73,217,240,241,38,231,152,192,11,221,135,5,224,248,136,237,111,235,224,220,173,
14,237,12,49,251,154,247,89,238,79,219,31,231,19,216,5,230,125,205,137,208,14,203,238,210,100,3,79,245,172,214,14,246,241,251,230,237,223,13,90,251,80,253,188,0,124,7,17,7,156,
232,127,228,196,228,105,201,20,213,22,248,186,223,142,220,134,6,39,0,247,242,153,251,152,0,230,235,5,252,1,20,88,0,121,237,141,230,236,223,249,239,234,215,243,205,152,231,196,249,251,
19,67,23,163,250,63,249,65,234,205,246,72,255,145,231,136,244,243,229,140,224,24,253,128,226,86,224,66,255,71,244,156,251,255,25,34,244,46,254,97,2,61,251,43,9,13,241,151,239,21,
247,221,236,64,253,138,7,48,251,203,234,63,227,104,252,252,252,183,212,224,239,128,252,1,235,97,0,251,38,99,246,22,221,250,1,32,239,10,221,77,24,48,26,131,245,205,18,228,14,62,
227,204,11,233,14,196,225,43,254,32,8,38,251,122,13,130,30,64,4,202,7,134,1,113,249,236,234,185,237,55,237,218,249,153,250,221,241,31,243,16,9,137,0,211,1,22,253,192,252,208,
246,68,238,134,57,252,46,27,231,6,199,14,41,199,44,127,51,37,255,189,210,44,218,210,230,223,251,223,230,83,232,203,217,86,36,82,57,115,18,23,212,217,230,231,239,121,220,246,14,244,
19,130,12,116,36,57,51,37,37,146,42,109,42,152,222,59,209,36,19,201,51,208,239,102,253,243,253,137,242,184,203,74,218,6,15,1,63,244,43,224,20,210,18,74,251,229,18,119,26,13,
211,73,237,190,221,149,18,164,62,195,249,11,252,105,241,99,10,230,42,248,14,178,28,86,251,132,217,33,243,171,56,114,21,59,31,138,27,61,230,66,44,105,7,11,1,70,5,221,46,195,
47,244,250,40,198,240,200,219,232,252,29,112,4,141,62,216,9,73,4,134,226,58,217,220,212,82,212,159,219,3,220,176,30,1,48,45,39,106,41,207,21,8,18,246,235,181,236,197,237,136,
222,192,238,26,40,20,26,144,46,255,37,105,40,52,9,218,38,186,0,191,236,177,5,241,13,143,3,247,229,172,241,68,8,224,253,193,203,19,201,204,210,146,218,119,238,19,37,119,52,37,
43,75,253,232,3,79,9,81,8,199,3,31,26,161,252,225,44,210,21,233,4,112,33,200,32,32,64,164,31,121,18,109,30,206,227,174,247,204,237,138,245,125,21,15,18,89,35,91,9,107,
0,212,4,87,19,78,255,82,239,157,27,46,27,109,57,219,33,3,230,44,222,165,221,248,217,89,46,215,63,9,64,230,43,113,30,111,33,14,14,9,21,174,51,83,61,150,53,53,50,218,
16,156,239,30,253,110,26,100,9,199,25,94,29,18,31,61,253,247,236,104,246,36,22,136,15,168,252,105,230,90,246,248,21,146,26,200,34,9,57,55,51,84,34,96,14,186,10,186,33,115,
59,165,34,66,31,167,31,252,45,71,5,211,212,190,226,230,243,234,17,96,29,30,39,96,46,22,31,66,16,169,219,215,211,209,233,20,247,150,235,188,0,99,246,69,2,219,9,48,252,205,
235,251,238,222,245,144,244,91,14,28,15,40,249,151,237,240,229,164,241,172,238,244,241,71,244,45,252,78,235,142,217,102,232,159,230,37,213,208,227,137,233,189,226,178,220,15,223,21,219,237,
211,45,201,133,199,87,200,64,205,81,202,43,225,173,235,184,240,58,234,149,200,65,210,195,202,140,220,117,220,140,198,59,197,223,191,110,192,41,192,34,221,191,217,51,250,222,239,223,191,36,
198,253,199,69,209,221,218,244,234,117,214,162,209,61,239,178,212,223,191,194,207,74,228,149,230,6,224,180,225,237,227,122,228,18,210,216,196,117,213,43,213,19,218,54,216,29,8,208,24,90,
14,205,238,228,210,188,223,111,7,147,6,138,11,109,2,185,13,242,48,180,19,246,246,204,245,7,13,46,20,66,16,219,23,56,25,121,34,152,8,134,234,75,229,158,253,146,253,77,247,138,
6,213,246,33,253,159,13,245,13,31,17,246,17,131,20,217,21,162,32,230,21,127,14,114,14,222,7,120,253,87,242,56,246,243,14,18,4,87,251,246,251,78,227,16,250,252,16,94,254,175,
227,210,238,118,2,22,17,2,248,120,230,144,233,166,226,140,223,10,232,18,231,17,217,215,200,134,195,228,192,100,213,28,231,155,247,47,223,68,209,122,208,223,221,180,238,186,243,245,231,25,
229,123,218,3,208,9,193,48,193,126,206,37,238,63,237,189,192,223,191,223,191,11,195,117,211,184,205,141,201,204,199,137,213,200,204,167,225,198,218,48,209,79,239,213,231,143,239,217,252,238,
220,223,191,68,192,70,193,132,210,198,234,176,238,72,215,126,226,146,250,101,19,69,17,82,242,152,247,130,5,88,13,29,15,72,3,126,250,17,237,71,254,100,252,36,8,32,19,123,5,48,
12,25,14,26,13,249,21,81,33,227,26,25,1,253,20,41,15,181,12,209,29,39,32,136,20,98,18,198,28,105,49,49,63,83,63,223,47,132,33,132,43,213,23,193,36,208,39,176,39,223,
48,94,54,74,41,39,40,159,52,229,61,194,42,99,48,165,45,70,38,91,31,101,32,38,43,153,52,93,58,142,60,149,37,130,43,152,52,76,61,57,52,65,33,76,31,58,39,159,31,225,
34,191,33,234,42,145,51,192,41,222,39,95,37,31,49,195,48,13,44,69,46,138,21,16,38,66,16,18,39,105,35,127,24,188,11,107,248,205,10,221,12,119,18,253,29,129,33,54,27,132,
237,171,217,243,234,149,6,10,23,36,27,20,26,34,27,33,7,155,3,62,249,37,235,99,246,128,240,254,1,103,21,239,24,144,25,209,7,238,239,181,3,47,37,113,24,159,6,250,249,187,
247,12,4,235,245,85,240,114,247,247,1,9,249,6,252,94,240,214,233,68,3,219,8,87,12,157,18,227,4,148,250,220,244,51,254,120,18,88,42,34,37,158,16,186,4,228,0,127,252,98,
10,194,249,162,249,10,15,242,18,31,10,219,242,189,0,71,4,6,26,181,17,59,5,217,13,94,9,86,6,134,12,81,19,171,253,254,2,45,7,119,9,249,22,196,18,83,21,191,31,73,
34,219,9,18,14,123,27,109,16,164,17,177,18,148,32,92,31,184,20,161,10,143,17,240,19,5,4,67,13,51,31,87,39,66,46,172,30,246,21,230,9,56,15,127,13,54,16,33,15,127,
10,234,15,222,30,125,34,239,34,120,20,73,15,150,23,221,24,19,20,250,17,136,30,68,26,172,19,142,24,215,25,117,32,217,32,67,35,134,27,135,30,97,29,110,17,144,7,181,15,99,
7,66,249,155,250,84,247,94,253,140,14,153,22,12,253,249,249,82,3,1,10,169,254,240,238,227,243,164,253,73,1,69,244,88,230,250,228,31,242,135,247,64,250,13,246,16,247,44,247,60,
244,148,238,146,238,185,238,255,228,77,230,72,208,208,195,35,200,182,210,178,209,7,208,229,204,194,202,133,207,209,198,211,205,52,205,47,209,48,218,138,223,149,224,193,210,11,203,53,207,118,
192,2,196,160,193,168,192,36,192,223,191,109,192,99,197,48,199,40,197,17,197,31,209,249,197,39,197,241,209,45,195,64,192,206,195,99,193,152,200,103,206,171,229,208,229,58,218,54,212,100,
219,225,219,227,208,231,207,228,229,218,240,129,246,44,0,238,247,205,241,19,241,65,239,206,231,0,230,76,237,112,239,218,229,156,227,160,224,8,231,150,230,15,243,182,4,190,249,196,243,99,
244,201,253,51,2,240,10,27,11,226,17,69,9,244,2,240,249,115,3,60,14,192,16,121,5,62,6,148,8,113,5,248,4,205,16,253,17,154,19,137,24,97,18,183,25,145,32,158,25,113,
14,18,15,230,13,16,15,72,7,251,0,188,6,87,13,20,28,136,20,242,16,204,2,29,255,65,8,61,2,56,5,9,253,187,252,136,1,23,5,174,255,43,250,229,236,181,233,140,234,82,
225,194,229,202,234,211,247,95,234,8,234,150,237,78,238,192,239,144,228,72,224,219,218,213,218,163,215,177,228,108,237,95,233,178,223,95,230,56,231,216,237,189,233,248,226,8,225,51,237,190,
232,36,229,181,229,175,231,99,223,151,217,232,212,185,217,154,215,228,217,137,227,132,227,199,220,79,220,144,227,44,230,57,238,184,239,173,247,252,242,194,244,109,247,109,244,31,246,250,242,18,
239,169,226,210,225,139,242,208,248,221,253,72,240,125,242,75,249,156,252,216,244,143,246,208,253,233,251,207,249,113,240,63,243,78,241,195,238,132,238,176,239,170,242,154,244,239,243,173,249,0,
245,169,247,252,239,205,239,235,243,46,253,205,249,75,254,50,11,200,11,114,254,167,3,167,14,23,13,97,5,229,5,244,4,179,1,8,10,96,10,70,13,167,12,188,3,75,10,40,5,214,
9,52,11,173,12,157,11,214,2,51,13,231,16,117,11,223,16,206,16,185,25,51,21,93,24,244,24,27,24,238,26,187,29,186,29,70,30,34,33,132,39,249,42,57,43,239,37,163,38,144,
35,13,36,243,32,160,34,159,35,19,32,71,35,55,45,7,45,81,49,229,44,247,43,63,41,32,42,104,42,69,48,64,46,121,46,3,49,180,49,145,54,172,56,84,61,253,58,176,58,141,
53,55,57,17,61,91,52,172,51,119,58,32,59,44,58,133,55,254,53,210,56,125,59,12,58,192,55,218,54,222,46,137,47,4,47,92,44,194,44,34,46,195,42,141,43,218,42,174,47,254,
43,45,41,178,39,102,41,31,41,117,40,201,41,164,43,45,41,62,35,231,30,43,35,158,36,20,37,219,38,23,42,26,43,217,41,160,39,67,29,67,25,239,22,35,22,14,22,118,20,130,
18,32,17,9,13,171,12,255,10,102,5,54,10,121,10,188,3,211,0,110,0,130,7,52,11,183,13,112,9,35,6,89,8,194,6,174,5,200,4,24,0,104,3,235,255,76,2,130,255,195,
255,208,252,237,246,199,241,248,243,87,241,174,241,186,247,105,238,222,236,202,240,85,245,118,243,208,246,189,245,30,251,205,252,130,254,199,251,141,253,118,255,43,3,26,3,112,254,83,252,83,
0,165,3,184,3,51,2,203,3,217,0,1,249,152,249,166,255,83,3,195,1,36,1,45,246,41,237,76,241,34,247,104,239,98,235,163,243,253,243,17,249,3,247,220,247,226,250,200,250,129,
247,177,243,173,238,116,234,109,234,63,236,116,233,167,238,202,236,159,229,155,227,10,231,87,240,170,247,124,242,36,242,4,244,242,238,109,238,192,240,26,235,164,230,155,234,237,230,243,224,173,
221,12,218,154,222,116,220,112,220,239,218,82,222,85,228,51,233,173,230,166,226,211,222,105,226,97,225,240,220,17,223,209,221,209,229,232,227,117,225,130,218,3,222,45,234,167,235,174,234,222,
235,195,245,100,246,60,241,65,240,95,234,172,234,8,237,219,233,97,231,253,232,209,234,250,231,137,238,15,248,168,252,254,249,165,254,164,252,73,250,104,0,248,2,29,4,237,1,96,3,89,
9,145,13,33,11,73,14,244,11,150,12,178,14,99,15,195,14,136,16,216,18,158,15,201,15,184,18,162,17,116,21,67,20,91,21,12,23,251,27,55,26,76,24,5,18,16,19,132,24,207,
27,125,25,247,25,106,27,192,25,23,21,176,21,92,22,141,24,216,20,150,19,163,24,78,20,188,21,190,22,81,18,154,17,224,17,102,12,60,13,126,12,148,5,11,7,183,5,9,4,231,
1,68,253,223,255,80,0,27,252,207,250,189,249,180,243,127,241,96,236,62,238,55,237,252,239,188,238,166,237,160,239,98,234,20,237,173,232,140,232,29,236,84,230,174,231,60,230,37,227,206,
228,80,230,73,230,30,230,112,232,163,234,36,231,41,226,8,226,131,227,172,226,70,224,228,222,46,221,234,221,215,220,66,221,148,219,151,220,84,225,14,224,123,218,16,219,180,218,238,219,188,
218,164,221,151,221,128,225,8,223,13,224,114,226,245,224,114,229,2,229,111,229,3,232,99,230,29,227,95,230,242,228,105,228,72,228,189,228,170,230,119,232,159,235,150,231,121,237,116,241,195,
240,76,242,164,238,104,238,62,234,162,232,178,234,110,235,158,237,48,237,210,239,34,241,7,240,83,236,121,241,58,248,182,246,36,249,86,250,123,251,9,251,152,255,174,0,170,253,27,250,79,
253,187,1,28,3,64,1,155,0,231,4,251,3,229,7,183,6,237,5,122,6,184,10,168,13,255,15,166,17,253,23,160,28,211,25,16,26,252,25,77,24,84,25,177,28,228,17,223,15,63,
14,76,14,55,19,193,21,54,24,39,29,103,30,218,28,44,29,225,25,207,26,2,26,149,26,116,26,250,24,34,25,11,28,244,25,26,24,91,21,46,21,63,25,81,26,148,23,133,20,105,
21,207,21,218,18,219,15,255,9,217,12,129,12,137,6,69,5,114,5,185,3,139,4,121,255,179,2,141,1,136,254,45,255,72,251,46,254,122,252,220,247,107,247,137,246,40,249,102,244,149,
243,10,239,229,235,39,233,237,232,254,231,185,228,226,222,130,221,236,222,152,222,125,215,212,214,208,218,6,220,78,222,77,223,20,217,179,216,48,218,53,215,151,213,234,208,130,210,100,215,161,
216,27,217,113,218,18,223,1,223,94,223,192,219,37,218,131,219,74,222,107,221,75,224,129,225,190,224,65,225,123,227,151,225,143,229,201,223,249,222,1,228,195,230,173,235,121,238,144,240,162,
241,240,237,30,244,148,243,197,239,24,242,172,245,189,251,170,251,33,253,246,0,127,3,28,3,51,9,188,13,147,14,165,17,211,21,244,22,67,24,242,23,206,20,209,25,16,32,111,33,214,
27,116,29,236,31,191,32,129,39,122,41,160,38,165,40,76,39,219,36,126,36,131,40,57,42,126,44,48,42,134,40,125,43,30,42,63,42,177,40,137,38,73,35,83,35,31,34,145,37,52,
38,223,34,65,33,1,35,57,34,173,32,187,29,127,25,21,31,130,34,164,29,183,28,151,29,177,25,195,23,196,22,35,22,53,20,158,17,123,17,94,15,22,13,176,13,237,14,233,11,184,
9,67,8,246,8,83,7,119,7,118,8,31,7,225,5,78,254,58,253,123,255,155,254,180,0,169,254,246,3,61,8,0,6,211,5,133,1,29,1,174,252,100,249,99,251,157,248,111,244,250,
245,6,252,131,249,79,247,128,244,164,245,119,248,63,245,189,242,123,243,112,240,35,243,72,246,45,243,76,243,238,246,208,242,51,243,245,240,94,237,253,234,126,235,155,237,138,239,171,244,248,
246,84,248,199,249,149,242,192,241,123,242,16,241,205,245,214,244,198,247,189,248,13,250,231,246,190,243,67,247,139,249,223,246,246,245,17,247,15,249,97,250,245,248,205,247,242,254,105,252,13,
254,186,253,237,254,96,2,41,255,31,254,192,255,180,4,118,6,93,8,245,12,48,14,232,16,46,15,238,12,39,12,31,11,224,11,237,13,206,10,12,14,183,18,74,20,175,13,200,14,133,
18,212,18,107,20,123,24,174,24,116,26,79,27,196,22,8,21,160,18,110,17,55,20,219,20,209,20,25,21,153,19,37,21,188,21,23,24,153,22,132,20,166,22,107,19,107,16,115,14,7,
17,244,14,55,14,23,15,117,17,196,14,139,15,132,12,3,14,190,18,95,17,68,14,37,14,178,15,252,18,133,18,92,16,234,12,15,9,71,4,82,7,99,8,33,7,160,10,11,8,56,
9,184,8,177,5,40,2,240,254,64,250,7,251,83,254,104,251,5,251,254,248,232,250,229,248,110,249,92,249,49,250,222,249,137,245,79,245,129,245,114,245,110,245,226,245,135,243,182,242,48,
237,165,236,59,239,214,239,253,237,83,235,16,234,35,232,143,233,204,234,45,235,1,234,98,236,210,233,202,229,74,231,140,234,212,237,65,234,78,235,7,236,61,232,56,229,13,226,78,228,56,
229,250,228,34,228,58,227,207,226,64,224,75,228,253,227,232,227,248,225,32,226,207,224,151,226,85,228,21,228,155,228,222,226,107,225,109,230,167,233,229,230,209,233,204,241,109,237,148,233,165,
234,180,237,207,237,77,237,50,239,114,239,139,237,36,237,250,236,40,235,32,235,49,235,75,236,105,239,148,237,196,236,141,239,77,240,36,238,57,242,198,241,116,241,202,239,228,242,85,243,144,
242,128,245,79,245,164,242,41,241,217,241,200,239,5,239,97,240,3,238,140,240,225,244,210,239,210,236,111,239,49,239,93,240,58,240,0,238,11,236,0,237,68,235,143,234,234,233,200,236,64,
240,14,242,0,240,80,237,239,237,160,236,247,233,189,234,97,238,222,235,212,231,112,230,40,229,51,228,212,228,34,227,166,228,86,226,255,225,75,228,121,227,199,231,122,234,172,232,172,232,147,
231,234,234,39,235,239,232,33,232,243,233,199,234,107,234,78,235,149,235,82,237,47,240,243,239,117,239,48,240,112,241,249,241,60,244,178,243,94,245,159,247,81,245,214,244,234,244,173,242,174,
245,10,246,187,245,206,248,160,250,208,250,196,251,118,251,207,251,252,255,83,253,173,255,151,3,166,3,98,2,15,0,30,0,125,255,91,254,16,250,136,248,60,252,41,253,27,254,104,251,50,
251,14,255,228,0,182,2,183,3,206,2,248,1,199,255,106,254,119,253,80,0,19,5,220,3,105,1,26,3,162,7,139,8,91,7,68,3,162,1,185,1,144,2,197,2,2,3,71,5,125,
5,217,7,114,7,124,9,220,9,229,8,28,9,104,7,233,7,70,9,9,6,81,4,107,3,255,3,125,5,93,12,205,10,135,9,212,11,71,10,51,8,45,11,130,9,55,6,240,2,39,
2,213,2,150,2,218,2,46,4,131,7,22,10,249,8,98,7,40,10,53,14,7,11,113,8,90,10,250,7,57,11,43,8,44,4,102,3,83,3,231,5,32,5,85,5,34,8,158,12,242,
9,11,10,43,10,75,13,138,13,106,8,27,8,197,9,110,15,129,14,85,13,129,11,108,14,27,19,64,17,230,14,122,13,13,15,46,17,232,17,99,15,43,19,165,23,254,22,99,22,159,
19,227,20,47,23,59,23,155,26,149,29,61,31,227,31,190,31,66,31,225,29,252,30,199,32,143,31,165,29,38,32,184,30,219,32,200,33,62,36,91,36,12,38,7,37,88,33,244,32,196,
30,218,30,3,34,29,36,237,35,58,34,83,36,6,37,212,36,142,38,237,37,252,37,77,38,96,38,225,33,166,32,34,34,130,33,223,32,67,32,168,31,89,31,144,31,6,29,69,29,235,
34,160,34,120,31,71,30,251,29,152,30,131,28,80,24,138,23,167,24,150,26,11,23,116,21,63,24,59,28,130,27,174,25,179,24,130,23,141,25,40,26,216,23,49,22,141,21,169,20,39,
19,0,18,238,18,230,17,97,17,234,17,81,18,132,15,98,14,57,15,77,17,193,15,108,13,243,12,233,13,173,14,209,13,241,9,83,10,228,8,197,7,150,8,106,8,135,9,144,9,89,
7,130,5,86,7,44,7,26,6,46,6,231,5,226,3,117,3,221,1,122,2,83,2,56,4,88,2,170,253,223,248,224,249,155,250,205,246,68,248,189,247,193,245,105,246,179,246,81,245,99,
247,198,247,154,247,51,246,211,242,47,242,223,239,194,238,0,237,53,239,247,239,248,240,120,243,213,242,59,241,207,240,202,241,113,241,170,241,111,242,196,240,224,239,225,238,35,239,203,238,238,
237,187,238,242,240,108,241,176,239,228,238,174,239,243,239,138,243,106,242,154,238,205,237,154,239,211,239,151,240,191,243,128,243,173,242,42,242,24,242,10,243,149,242,3,245,27,247,134,246,0,
248,247,246,247,244,136,244,215,245,71,246,162,245,125,245,80,243,228,243,191,245,78,245,52,246,52,247,180,246,142,245,50,242,122,241,241,241,176,240,235,240,235,241,220,241,25,243,180,242,224,
243,93,242,197,242,189,241,140,240,121,242,180,240,140,238,80,237,245,237,106,237,45,237,179,237,19,237,83,235,151,233,62,234,128,232,180,233,172,235,151,235,36,234,38,232,36,232,20,232,179,
232,92,227,176,225,241,226,4,227,163,225,160,225,226,224,159,223,196,225,202,224,60,223,6,223,121,220,37,217,207,216,200,215,123,215,178,218,152,219,243,218,207,218,202,217,189,218,154,217,162,
215,200,217,131,220,128,221,87,220,39,219,44,216,152,213,21,215,110,217,138,220,102,223,254,224,3,224,48,222,42,220,255,216,138,219,215,222,17,224,95,222,121,223,14,226,180,225,144,226,139,
230,194,233,233,231,199,234,182,235,164,232,149,230,232,229,2,232,41,235,80,238,240,237,180,241,200,243,240,242,11,244,136,244,114,241,253,242,94,245,182,246,58,246,146,248,84,251,16,249,17,
249,210,248,17,245,227,244,1,246,77,246,39,246,78,248,107,250,156,250,30,255,162,255,195,254,61,0,240,0,200,253,132,254,113,251,76,244,1,251,22,252,26,255,186,3,119,247,135,240,209,
242,237,242,23,255,133,0,224,8,145,5,13,14,3,10,18,253,83,250,168,254,84,249,125,2,174,251,87,249,249,236,249,240,165,244,35,254,139,0,203,5,72,7,153,5,219,5,29,11,43,
13,90,2,36,2,14,7,171,7,153,17,33,20,81,32,53,33,136,36,132,21,141,7,126,255,193,2,199,7,70,6,216,6,197,5,25,8,64,13,253,17,145,21,22,22,189,19,21,20,206,
25,178,30,141,26,99,26,134,27,22,27,41,22,210,27,22,26,159,34,60,40,199,40,64,30,142,28,189,28,117,27,80,27,124,24,203,28,91,42,164,48,110,48,221,46,186,37,32,26,23,
24,147,19,231,20,90,23,60,26,59,25,127,26,74,30,35,34,92,28,112,29,122,28,51,29,11,34,207,33,119,30,184,31,112,33,111,35,184,38,102,40,192,35,51,32,68,32,119,34,124,
31,78,32,75,30,62,30,65,30,127,35,166,35,24,34,61,34,30,35,207,35,249,32,158,28,161,25,152,25,81,27,207,29,218,31,162,28,156,26,90,28,250,28,232,27,48,29,176,31,203,
32,159,35,199,35,203,33,99,31,205,32,165,31,138,32,237,31,154,33,75,37,223,33,232,31,174,32,143,32,77,30,114,28,144,30,30,34,76,34,206,30,172,27,234,24,163,24,120,18,99,
16,47,19,78,23,121,27,104,28,22,28,55,28,155,24,226,20,220,15,180,12,57,15,215,15,248,17,60,17,61,19,124,21,209,22,93,21,29,14,226,12,160,8,220,6,239,6,75,5,154,
3,217,1,70,3,95,3,158,5,215,6,71,4,213,1,216,0,244,255,104,1,151,4,203,2,160,2,45,3,81,3,87,5,34,8,186,6,196,3,249,2,39,2,209,254,179,252,147,255,200,
1,227,2,219,255,167,254,240,251,24,250,210,250,35,248,112,245,213,241,142,243,186,244,106,246,164,245,24,245,83,244,227,242,13,242,161,243,229,244,229,243,220,242,53,244,5,243,253,241,119,
243,189,245,186,246,215,245,28,245,164,245,220,245,176,242,66,243,240,241,103,241,79,242,7,244,218,242,221,242,86,243,161,244,28,246,169,246,6,244,90,243,43,241,160,238,141,236,69,238,198,
239,136,238,255,240,147,243,138,246,110,247,156,248,234,249,215,250,235,247,32,247,214,248,75,250,147,250,52,249,90,248,238,245,122,245,164,242,249,241,30,243,64,243,18,247,184,250,241,250,237,
247,241,244,64,245,154,243,249,242,26,245,139,245,176,245,110,247,233,247,229,246,54,245,179,244,22,247,73,246,236,247,10,249,14,249,132,249,141,250,136,253,43,253,191,248,196,246,125,246,153,
242,161,238,76,237,215,233,224,232,120,234,93,236,74,236,77,238,192,241,64,241,199,241,36,242,241,238,175,234,171,231,184,230,103,228,131,230,12,231,159,231,131,232,190,232,148,233,197,233,51,
234,74,231,46,229,206,230,106,232,139,231,118,230,129,231,114,229,228,228,121,228,103,226,194,225,104,227,25,229,134,230,166,231,28,232,86,234,89,235,74,235,226,234,240,234,253,233,143,232,183,
232,252,233,79,235,128,237,76,239,22,240,157,238,219,239,76,239,150,235,39,235,36,235,230,237,12,241,251,241,98,242,97,244,42,245,139,244,96,242,191,242,140,243,75,245,248,244,168,244,223,
245,78,247,101,249,243,248,225,246,128,247,219,249,247,249,124,251,111,251,160,251,82,252,209,253,70,253,183,252,61,254,197,255,51,2,200,3,107,2,130,255,113,255,185,254,140,255,137,255,252,
255,185,255,72,0,227,255,254,251,213,251,4,255,8,2,66,4,6,4,130,0,59,254,7,254,14,254,74,255,234,255,115,0,241,255,236,255,106,1,98,1,96,255,90,254,89,253,93,253,218,
252,191,251,214,251,61,251,110,252,144,252,183,252,247,253,179,253,37,0,253,2,245,3,237,4,225,5,123,6,95,6,121,4,55,5,207,6,38,7,84,5,240,3,129,5,197,4,191,3,186,
3,8,4,233,5,53,8,93,9,0,8,122,9,117,10,18,11,187,9,141,8,69,6,238,4,135,4,152,1,6,1,236,3,133,5,205,6,44,5,58,4,178,7,181,9,123,13,121,16,220,
17,98,18,0,18,247,16,9,14,114,12,95,13,31,13,88,14,195,14,35,14,156,15,68,18,185,19,15,20,13,20,190,18,55,17,199,16,172,16,216,14,244,12,18,11,139,10,12,10,242,
9,120,9,51,11,15,14,22,15,54,15,112,13,8,12,255,10,181,8,56,6,105,6,180,6,127,7,119,7,121,6,157,6,78,6,136,5,174,5,41,3,97,255,14,252,6,249,125,249,173,
253,255,0,160,3,125,5,160,6,185,7,230,6,242,4,135,2,147,0,225,255,137,254,142,254,155,254,106,0,105,2,71,5,81,7,219,8,39,10,37,10,239,6,45,3,67,1,127,0,14,
2,91,4,235,3,58,2,180,1,175,0,176,3,116,7,207,8,240,10,196,11,188,10,13,9,138,7,163,5,38,4,134,4,214,4,209,5,132,7,155,8,140,8,179,9,40,12,230,13,231,
15,101,15,70,15,231,15,136,13,152,11,147,10,41,7,248,6,216,9,108,12,12,14,100,14,67,17,136,18,90,18,62,17,159,15,203,13,33,11,150,10,116,10,220,12,23,16,210,16,192,
15,247,12,202,10,119,9,229,8,193,7,117,7,18,10,17,12,157,13,247,12,34,13,142,14,33,15,25,14,157,11,242,9,131,7,69,7,188,6,16,7,228,5,237,5,169,7,11,7,157,
7,166,8,204,8,92,7,198,3,178,0,86,255,47,255,220,255,243,255,101,255,227,254,241,254,93,0,45,255,53,255,248,255,66,1,90,1,76,1,59,2,103,2,139,1,191,255,143,253,61,
252,39,251,79,250,240,250,208,250,94,250,139,252,171,254,22,254,207,252,2,253,37,252,79,251,68,250,81,247,230,245,215,245,186,244,169,244,68,245,177,244,107,245,109,247,189,246,120,245,217,
244,24,244,147,244,97,245,109,245,126,244,0,244,145,243,236,241,234,241,141,242,221,244,203,245,110,245,160,244,185,243,213,244,88,244,240,244,205,244,26,246,225,245,241,243,196,242,96,241,232,
239,71,240,26,240,40,241,98,242,107,243,242,244,78,245,101,246,215,245,113,243,225,242,46,242,194,242,48,243,136,244,224,244,91,244,142,244,15,243,140,241,141,241,160,240,55,240,35,240,213,
241,101,242,190,243,143,245,184,245,171,245,133,243,43,242,145,242,88,242,185,242,69,244,123,245,164,245,117,246,193,246,210,246,31,248,142,249,54,250,55,249,2,249,180,250,227,251,38,251,50,
250,200,249,39,250,218,250,173,251,199,251,26,253,112,253,216,251,219,251,229,251,164,251,176,250,78,250,10,251,16,251,240,251,213,250,221,249,1,250,47,250,123,249,130,248,121,248,248,249,116,
252,43,254,35,253,81,253,148,253,237,252,201,251,233,251,171,253,187,255,62,1,220,2,240,2,40,1,63,254,159,252,57,251,150,251,28,252,160,251,190,251,79,253,72,254,30,254,81,254,44,
253,132,251,219,249,42,249,33,248,192,247,132,248,203,248,108,247,193,246,16,247,201,246,85,247,68,248,1,247,148,246,22,247,44,246,101,245,10,245,201,244,235,244,125,246,159,248,9,248,21,
247,111,247,76,246,39,246,54,246,124,246,210,246,206,246,151,245,12,245,87,247,11,250,132,252,42,251,40,251,1,252,252,251,182,252,221,251,180,249,134,248,243,247,13,249,153,250,130,251,25,
253,103,255,113,0,25,1,14,3,0,5,43,5,19,4,101,2,201,1,130,1,144,1,107,3,121,5,54,7,113,7,196,7,75,6,46,5,8,5,214,4,89,7,100,8,3,8,11,9,137,
8,108,9,250,10,237,11,179,11,177,11,110,11,31,11,186,9,77,9,55,9,107,9,108,7,124,5,101,6,149,8,176,9,213,8,109,8,90,8,249,8,95,9,184,7,74,6,168,3,203,
1,15,0,168,255,171,0,10,1,249,0,144,0,1,2,206,2,45,3,156,2,178,0,125,0,49,1,196,0,101,255,209,253,41,253,232,253,246,253,34,255,51,0,27,1,206,1,152,1,88,
1,202,0,165,0,34,0,238,254,7,254,128,253,225,251,96,252,54,252,7,253,62,253,194,252,2,253,32,252,76,252,165,253,227,253,208,254,13,0,120,255,63,255,160,255,159,255,117,255,121,
0,44,2,131,1,243,0,149,0,137,0,182,255,189,255,144,1,3,3,105,4,36,5,239,3,176,1,88,1,6,2,112,2,150,2,131,2,31,2,57,3,177,4,86,4,90,3,35,3,144,
3,77,4,151,3,146,3,51,4,22,6,121,7,241,6,194,5,249,4,205,4,101,4,92,4,222,4,42,6,14,8,176,8,193,8,185,8,146,8,137,9,52,10,184,10,205,10,250,8,180,
7,43,8,15,10,25,11,218,10,108,10,89,10,245,11,41,13,14,13,191,12,122,12,230,11,241,10,188,8,247,7,65,7,110,6,161,7,248,7,230,8,163,9,92,9,55,9,182,9,80,
9,159,8,143,9,66,8,83,7,222,6,176,6,168,6,242,6,130,7,231,7,62,7,255,6,194,7,214,7,216,8,18,9,167,8,226,7,203,7,189,6,219,5,116,5,215,5,4,8,145,
8,44,8,53,7,247,6,15,7,111,7,92,9,189,8,173,8,16,8,34,7,229,6,41,6,39,5,169,4,12,5,30,5,30,4,2,4,189,2,213,2,49,4,176,4,151,4,0,5,143,
4,68,4,225,3,194,3,136,4,129,5,126,4,104,3,121,3,143,3,140,3,247,2,93,1,111,0,146,254,163,254,135,255,169,254,58,255,105,1,65,2,59,1,236,0,129,1,201,1,113,
0,149,255,213,255,108,0,153,0,154,0,6,0,231,255,236,0,31,0,132,254,129,254,74,255,161,255,147,0,94,2,153,2,147,2,58,1,159,0,103,255,76,255,233,255,206,255,172,255,244,
255,218,255,38,0,133,1,78,3,59,4,116,4,186,2,83,1,205,255,26,254,178,254,85,255,14,255,34,255,170,254,166,254,91,255,68,0,98,1,217,0,230,0,73,2,191,2,160,3,176,
3,20,3,68,4,226,5,199,5,199,4,243,3,56,4,115,4,213,3,187,2,194,2,214,4,92,6,36,6,16,7,31,8,232,8,127,8,98,7,164,7,43,8,231,8,140,7,39,6,251,
5,42,5,114,4,176,3,4,4,223,3,226,3,194,4,127,5,213,6,226,6,29,7,2,7,241,5,26,5,110,5,213,3,217,3,34,4,19,3,231,1,216,1,151,1,222,0,181,0,213,
1,176,3,42,5,57,5,152,4,131,2,112,0,146,254,42,253,244,251,82,252,82,253,36,255,137,0,46,0,166,255,182,254,15,254,22,253,176,252,84,252,234,251,37,252,227,250,90,250,42,
250,50,250,196,250,114,251,76,251,177,249,185,247,41,246,16,246,9,247,153,247,115,247,66,247,57,247,57,246,115,246,193,247,26,249,121,249,168,248,20,247,50,245,142,243,98,243,61,243,192,
242,11,242,53,241,25,241,161,240,4,239,76,239,226,239,82,240,101,239,254,238,62,239,33,239,130,239,216,239,177,240,98,241,167,240,251,239,25,239,140,238,172,238,176,239,217,239,215,240,218,
240,195,240,216,240,191,240,128,240,180,239,86,239,70,239,90,239,8,239,235,237,138,237,186,237,132,238,36,239,103,239,27,239,51,238,176,237,48,238,1,239,179,239,193,239,194,240,194,241,41,
242,143,242,232,243,87,244,224,243,191,243,6,245,69,245,31,245,183,244,226,244,253,243,10,244,207,244,37,245,252,244,143,245,138,246,50,246,135,244,226,243,238,242,29,242,52,242,200,242,149,
243,91,244,214,244,4,244,239,244,118,245,195,244,208,244,125,245,176,245,224,244,92,243,210,242,59,243,240,243,247,244,135,245,202,245,188,245,152,246,87,247,30,247,72,246,238,245,187,245,109,
245,142,244,13,244,22,245,104,246,28,247,162,247,232,247,205,247,185,248,232,249,17,250,127,249,221,249,192,249,77,249,24,249,106,249,98,250,111,251,115,252,58,252,204,251,189,250,219,249,175,
249,129,250,71,251,248,250,169,250,239,250,3,251,75,251,142,251,61,251,91,251,219,252,209,252,30,253,146,253,77,253,80,253,169,252,252,251,199,251,232,251,215,251,137,252,211,252,223,252,15,
252,185,250,227,249,35,249,168,248,122,248,121,249,3,251,105,251,50,251,187,251,238,252,135,254,138,254,86,253,89,252,103,252,41,252,13,251,85,250,126,249,221,248,212,247,53,247,109,247,119,
248,165,249,126,250,100,250,112,250,35,250,241,249,222,249,61,250,87,250,92,250,11,251,183,250,176,250,201,251,215,253,163,255,205,0,28,1,181,1,1,3,163,4,34,5,138,5,212,4,96,
3,100,3,97,3,181,3,20,4,237,4,35,5,204,4,148,4,232,4,9,5,119,5,13,5,242,4,114,5,63,5,230,4,208,4,76,4,204,3,146,3,9,4,153,4,212,4,201,5,28,
7,173,7,28,9,27,9,240,8,83,9,255,9,95,9,19,9,129,8,212,7,207,7,247,7,67,7,250,6,115,7,251,7,7,9,173,9,52,9,112,9,214,9,186,9,119,10,48,11,68,
12,9,13,244,12,123,12,164,12,227,13,137,14,220,14,122,14,46,15,76,16,207,15,130,15,120,15,128,15,18,16,112,16,243,16,110,17,103,17,0,17,175,16,95,15,123,14,252,13,100,
13,110,12,16,12,34,11,42,11,246,11,53,13,246,13,76,13,30,13,117,13,215,13,221,13,119,13,24,14,220,14,60,16,23,17,208,16,55,16,8,16,67,16,222,15,77,15,150,14,151,
15,73,16,19,17,118,17,77,17,180,18,26,20,85,19,82,18,158,17,152,16,215,15,217,16,98,17,69,18,158,18,158,18,19,19,222,19,178,19,144,18,211,17,32,18,180,19,252,20,54,
22,180,22,80,22,234,21,224,21,224,20,30,20,5,19,235,17,195,17,178,16,174,15,116,15,202,14,168,14,206,14,93,15,60,16,78,17,135,18,31,19,125,17,32,15,100,13,36,13,162,
12,243,11,17,11,28,11,54,11,0,11,108,9,114,6,244,4,120,4,193,3,35,2,187,0,16,1,41,2,32,3,205,2,210,0,43,254,58,252,225,250,216,250,138,250,149,249,253,248,88,
249,136,248,6,248,20,248,75,248,6,249,185,249,63,249,26,246,235,243,111,242,138,241,79,241,210,240,199,240,105,242,40,243,34,242,214,239,181,237,67,237,150,236,173,236,143,236,151,235,68,
235,33,236,183,235,55,235,165,234,43,235,145,236,169,236,36,236,239,235,248,235,224,235,238,235,1,237,34,238,179,239,105,240,143,239,166,238,166,237,153,236,246,234,213,233,154,233,59,234,160,
235,35,237,119,237,70,236,101,235,75,236,115,236,15,237,38,237,228,236,74,238,171,239,24,241,143,241,234,241,212,242,85,243,201,242,68,241,254,240,191,240,244,240,184,240,194,240,56,240,198,
239,9,240,50,239,95,238,86,238,243,238,9,240,23,241,85,242,234,241,101,241,13,241,221,241,247,240,245,239,136,239,170,240,38,242,127,243,32,245,207,246,253,246,95,247,189,246,188,245,206,
244,60,244,30,244,25,244,50,245,68,245,39,245,241,244,71,245,239,245,107,245,119,245,36,246,80,247,237,246,98,245,92,244,128,244,96,245,108,246,73,247,18,248,199,247,254,246,162,246,121,
247,126,248,224,248,137,249,135,249,222,248,195,248,73,249,47,250,81,250,51,250,119,250,46,250,20,250,156,249,198,249,148,250,59,250,24,249,111,248,17,249,231,249,44,250,201,249,175,250,102,
251,61,251,217,249,32,250,158,250,216,250,1,251,205,251,240,252,183,252,240,252,33,254,212,254,213,254,222,253,178,252,218,251,27,252,164,251,75,251,77,252,239,252,151,253,38,254,175,253,238,
252,132,252,78,252,105,251,193,250,146,250,113,250,212,250,34,251,114,251,36,252,148,252,158,252,132,252,43,253,245,252,191,252,41,252,36,252,110,252,12,252,226,251,249,251,198,251,84,251,129,
251,97,251,58,252,148,252,47,253,119,254,154,255,233,0,111,1,222,0,231,255,194,255,38,255,78,255,198,254,145,254,1,255,212,255,205,0,108,1,28,2,248,2,10,5,42,6,65,6,98,
6,5,6,52,5,195,4,134,4,77,4,247,4,11,6,182,7,128,9,217,10,189,10,150,10,135,12,202,13,211,14,243,12,230,11,180,11,228,11,15,13,45,14,68,15,231,15,223,16,110,
18,164,19,222,19,119,19,61,19,182,18,179,19,153,21,94,23,74,23,73,23,50,23,176,22,195,21,154,21,2,22,99,22,59,22,32,23,52,24,120,25,169,27,55,29,73,29,144,27,30,
25,87,24,92,23,28,23,124,24,240,26,139,27,182,26,226,25,117,24,214,23,46,25,242,26,138,27,227,25,177,25,48,26,134,24,253,24,204,28,46,32,103,31,59,29,31,27,39,26,68,
24,47,22,169,22,99,23,144,24,232,26,172,29,200,30,138,29,175,28,117,25,185,21,84,19,239,18,12,18,44,17,92,18,127,19,136,20,100,23,191,25,221,24,113,23,123,21,13,18,63,
17,238,16,18,15,112,15,228,14,169,13,7,14,73,15,20,16,211,15,139,15,23,15,204,15,8,17,103,17,128,15,31,12,193,10,120,11,199,10,233,8,3,8,97,7,32,7,128,7,199,
10,226,13,70,15,100,16,219,16,171,14,237,12,45,10,111,5,211,1,53,0,39,0,163,2,213,3,66,5,70,6,67,5,178,6,248,8,13,8,150,5,108,4,101,0,132,254,118,255,75,
1,230,1,156,0,221,255,63,0,86,1,180,2,151,1,245,254,159,252,214,251,105,254,219,255,100,1,147,1,251,1,9,2,1,0,229,253,130,254,198,255,119,0,164,1,136,1,224,255,88,
254,114,253,141,253,101,253,228,253,114,254,213,254,104,253,160,251,238,250,125,250,56,252,51,255,174,0,202,254,186,252,234,250,126,249,156,249,142,248,214,248,223,248,155,247,63,247,109,245,217,
246,55,248,208,250,27,254,255,255,28,255,210,253,204,251,200,248,134,247,119,247,165,247,141,247,147,249,71,252,15,254,173,254,240,253,94,253,202,252,110,251,123,250,181,249,212,249,207,250,55,
250,172,250,223,252,179,254,94,254,178,253,28,253,34,253,87,252,105,252,244,252,152,251,221,248,70,247,25,247,13,247,18,248,169,249,122,250,131,251,224,251,217,250,248,250,63,251,98,251,239,
251,210,250,50,249,211,247,100,248,198,247,12,247,96,247,135,247,134,249,217,250,131,251,235,251,84,251,213,250,29,249,37,248,173,245,252,242,177,242,84,243,170,244,237,246,254,247,143,247,134,
246,161,245,109,244,223,243,11,244,126,243,240,243,116,244,194,244,159,244,186,243,188,242,97,242,67,242,9,242,63,243,79,244,81,243,241,240,240,238,115,238,196,239,119,241,116,242,245,242,35,
242,131,242,237,241,154,240,36,240,20,240,42,240,82,240,174,239,188,239,159,240,180,242,5,245,133,246,187,244,126,243,196,241,40,240,56,239,59,240,55,242,2,245,28,247,150,246,135,244,86,
241,234,238,241,237,242,237,210,239,192,241,47,243,88,244,178,244,58,245,158,245,201,246,11,247,22,247,62,246,241,243,197,241,6,241,21,241,118,243,90,248,149,252,57,254,216,253,228,251,162,
249,151,247,82,248,24,251,38,252,6,252,205,250,129,248,240,245,126,245,36,247,26,248,174,248,186,248,88,249,241,249,41,251,41,252,216,253,155,255,233,255,230,254,219,252,87,251,164,249,11,
249,75,248,127,248,201,249,71,251,130,251,178,251,138,251,6,251,176,251,81,252,224,252,147,254,202,0,114,1,12,2,141,2,94,2,56,2,210,1,195,255,176,254,49,255,117,255,246,255,99,
1,117,4,119,7,151,9,174,9,5,10,156,9,134,8,253,6,240,5,103,5,208,4,15,5,7,5,54,6,86,8,1,10,78,11,87,12,189,11,17,11,205,10,82,11,150,11,181,11,174,
11,173,10,2,10,35,10,241,11,206,14,170,16,8,18,221,17,221,16,27,16,93,14,172,13,115,12,225,13,176,16,250,18,110,17,24,15,16,14,103,14,103,16,239,17,25,18,123,17,35,
16,46,17,93,19,235,20,55,21,77,18,199,13,168,11,47,13,12,16,210,18,41,20,212,19,245,17,202,15,230,14,210,14,245,15,10,16,43,15,35,14,183,15,129,17,149,17,205,16,230,
14,115,13,24,13,31,13,49,14,37,16,173,16,104,17,208,17,155,16,32,15,56,14,239,13,203,15,196,16,18,14,210,10,69,7,196,6,22,10,130,12,101,13,125,13,227,12,85,12,99,
12,191,11,233,11,143,12,79,12,212,11,214,11,156,11,161,12,166,14,218,15,36,15,108,15,168,15,68,16,191,17,228,15,39,13,103,11,69,10,52,11,96,12,129,12,239,11,58,11,134,
10,2,9,65,6,79,4,230,3,128,3,3,4,6,4,119,2,20,1,124,0,94,1,191,3,134,6,189,6,116,3,111,254,19,251,149,249,224,250,49,254,17,0,61,2,11,2,58,1,177,
255,239,252,244,249,20,247,69,244,13,242,120,241,104,242,204,244,30,247,223,248,222,248,97,247,168,245,45,245,207,245,179,246,248,245,252,244,85,243,81,240,234,238,223,239,90,243,202,247,13,
249,88,248,68,247,147,247,228,247,108,247,196,246,249,244,73,244,241,244,54,245,239,243,102,243,232,243,206,243,95,244,201,244,136,245,193,245,167,245,86,244,155,240,67,238,207,237,44,237,85,
238,27,241,116,243,64,245,117,247,134,249,184,251,182,252,86,251,106,249,115,248,240,247,44,248,217,249,162,251,14,253,131,253,151,253,161,253,141,253,65,253,81,253,122,255,246,1,84,3,176,
2,108,0,161,254,11,253,158,252,206,252,24,253,207,254,47,0,101,1,183,1,162,1,114,1,89,2,111,2,162,2,77,2,172,0,130,255,221,254,4,253,85,252,8,252,245,249,243,246,205,
245,98,245,33,246,150,247,83,249,25,250,81,250,63,250,139,249,95,248,192,246,220,243,196,240,183,238,94,239,51,241,87,242,125,241,101,240,191,237,82,235,180,233,127,233,42,235,137,236,205,
236,127,234,34,231,185,228,82,228,141,228,54,228,66,226,153,224,46,223,26,223,70,224,209,224,206,224,132,225,10,227,170,229,45,232,198,233,250,233,217,233,118,233,185,231,98,229,119,227,14,
225,162,223,254,223,81,225,38,227,63,228,227,228,195,230,26,233,235,233,211,233,186,231,197,228,13,227,7,226,243,224,242,225,92,227,42,229,218,230,38,233,97,234,124,236,218,238,200,241,231,
243,242,243,26,244,150,243,194,243,214,244,9,247,37,249,19,251,252,251,80,250,206,248,124,248,15,249,157,250,190,251,31,252,40,252,234,251,191,252,216,253,204,254,116,255,152,0,92,1,185,
1,208,2,207,3,172,5,209,7,126,9,29,10,194,9,192,9,151,10,234,11,211,12,97,12,231,12,114,13,11,15,115,16,116,17,62,18,180,18,84,18,220,17,136,17,233,17,223,18,227,
19,31,20,220,18,1,17,97,15,216,14,230,14,140,15,155,15,79,14,225,13,80,15,163,17,84,20,21,22,5,22,42,20,59,17,137,14,2,13,146,12,28,11,103,11,10,12,69,12,244,
11,16,11,54,10,47,11,208,11,174,10,250,8,210,6,148,5,40,6,162,7,44,8,191,7,1,7,44,6,27,6,254,6,214,6,138,5,143,5,78,6,245,7,107,9,27,10,201,10,147,
10,246,10,97,10,107,9,166,9,23,11,45,11,127,10,245,9,211,9,63,10,46,11,64,12,203,12,238,12,156,12,62,12,60,12,4,13,5,14,145,14,158,15,32,16,88,14,9,13,182,
12,134,12,17,13,97,14,240,15,99,16,35,16,164,15,28,15,143,15,16,15,125,14,200,12,54,11,103,9,51,8,33,8,232,8,39,10,52,10,118,8,171,6,52,4,38,3,71,3,211,
3,65,3,117,2,124,2,159,2,66,3,214,3,66,3,165,1,239,255,114,255,250,254,112,255,51,0,230,1,164,2,187,1,160,0,10,1,181,1,47,2,122,2,39,2,83,1,107,1,20,
1,77,1,217,1,144,1,82,1,206,0,109,0,77,0,22,1,214,1,253,1,17,1,100,0,77,0,77,0,14,1,100,2,134,4,184,6,223,8,199,9,58,9,35,9,178,9,212,9,67,
9,49,7,65,5,129,4,252,4,217,5,97,5,64,4,199,3,237,4,150,6,222,7,6,8,110,7,146,5,214,2,203,255,142,253,236,251,17,252,234,252,78,254,124,0,132,2,186,3,109,
4,193,3,71,3,25,2,47,0,229,255,89,1,36,2,207,2,249,3,50,3,185,1,138,0,125,255,196,254,172,254,48,254,200,253,164,253,49,253,186,251,15,251,96,252,29,253,94,253,113,
253,46,253,70,253,12,253,7,253,23,252,191,251,106,251,35,251,52,251,7,250,74,248,47,247,246,246,137,246,174,247,151,248,187,248,171,248,227,247,53,246,76,245,56,244,219,243,243,241,65,
240,19,238,157,236,82,236,64,236,0,236,153,236,26,237,89,237,231,237,232,238,238,238,249,238,181,238,246,238,117,238,2,238,196,236,177,235,153,235,70,236,101,237,60,238,195,238,198,238,110,
239,220,239,221,239,101,240,60,241,171,241,37,242,158,241,15,240,153,239,81,239,18,240,215,240,215,241,225,242,205,242,149,242,237,241,39,242,192,242,61,243,119,243,196,243,114,244,178,244,198,
245,250,246,32,248,131,248,76,248,148,246,135,245,208,245,109,246,218,246,253,246,195,246,228,245,71,246,114,246,13,247,56,247,75,247,28,248,175,248,178,249,30,250,31,250,76,249,5,248,215,
246,23,247,109,247,130,248,184,249,93,250,39,251,82,252,78,253,122,254,204,255,101,255,239,253,1,252,63,251,238,250,179,250,235,250,205,250,190,250,119,251,11,251,134,251,251,251,159,251,23,
252,55,253,121,254,36,254,101,253,199,252,165,252,187,253,54,255,232,0,187,0,225,255,234,254,21,254,17,254,101,254,177,255,45,1,31,3,36,4,189,4,75,5,17,6,180,7,251,7,251,
7,123,7,192,6,166,6,18,6,77,6,115,6,96,6,115,5,205,4,32,4,238,4,81,6,45,7,232,7,74,8,242,8,115,9,57,9,178,7,87,6,218,5,58,5,56,5,213,3,49,
3,88,2,56,2,174,1,152,2,63,3,225,3,70,4,137,4,204,3,36,3,134,2,9,1,137,0,12,0,4,255,250,254,201,254,201,255,39,0,134,0,222,0,134,1,111,2,206,2,168,
2,167,2,112,2,100,2,220,1,238,0,201,0,69,1,236,1,155,2,221,2,237,2,46,2,106,2,155,2,85,4,35,5,99,5,19,5,18,5,190,4,98,4,174,5,158,7,70,8,92,
8,119,7,208,6,58,7,165,8,199,8,36,9,220,8,92,8,229,7,8,8,11,9,139,10,153,11,71,13,46,14,81,14,110,14,47,14,223,13,31,14,165,14,136,15,107,16,225,16,230,
16,191,17,235,18,132,19,96,19,206,19,57,19,203,19,154,20,187,21,95,22,191,23,85,24,46,24,145,24,86,25,69,25,32,25,134,24,153,23,81,23,32,23,6,23,33,23,233,23,53,
24,16,24,110,24,108,24,178,24,3,25,141,24,202,23,85,23,145,22,113,21,254,19,69,18,247,16,230,16,113,16,244,15,80,16,171,15,193,14,67,14,74,14,1,15,147,14,121,13,57,
12,41,12,215,11,15,11,195,9,190,8,162,8,130,8,157,7,60,7,37,7,36,7,52,7,196,6,65,6,233,5,105,5,144,4,90,4,115,4,239,3,169,3,148,2,4,2,1,1,157,
255,33,255,67,254,254,253,170,253,179,253,22,253,249,251,208,251,207,251,132,252,249,252,70,253,176,252,178,251,15,250,88,249,237,248,132,248,149,247,45,246,244,245,43,246,249,246,103,247,255,
247,93,248,81,249,137,249,137,249,255,248,153,248,50,248,216,247,87,247,46,246,97,245,56,245,201,244,22,245,39,245,34,245,107,244,234,243,105,244,52,245,118,245,88,245,52,244,53,243,134,
243,107,244,120,244,219,244,122,244,101,244,203,243,170,243,187,243,79,243,33,243,109,242,195,241,179,240,80,240,98,240,245,240,241,241,201,242,99,243,233,243,109,244,172,244,113,244,169,244,94,
245,225,245,211,245,82,245,92,244,19,244,131,244,85,245,90,245,193,246,189,248,59,250,93,250,228,249,211,249,39,250,5,250,234,249,13,249,18,249,176,249,16,250,40,250,61,250,146,249,95,
250,200,251,170,253,225,255,184,1,202,2,88,2,51,2,105,1,246,0,83,1,85,1,14,1,11,2,92,3,28,4,14,5,188,6,187,7,19,8,20,8,1,8,37,8,94,8,90,8,248,
7,109,7,36,7,219,6,206,6,47,7,241,7,247,8,38,10,75,11,187,11,251,11,51,12,125,12,156,12,211,12,46,13,206,12,43,13,153,13,129,13,103,14,184,15,26,16,86,16,247,
15,223,14,248,13,169,13,166,12,39,12,137,12,105,12,211,12,14,14,176,14,161,14,119,14,208,14,119,14,239,13,125,13,174,12,212,11,32,12,211,12,196,13,174,13,133,14,196,13,53,
13,190,13,189,13,91,13,80,13,123,12,142,11,231,9,180,7,115,6,7,6,99,6,89,6,238,6,202,6,29,7,118,7,173,5,122,3,238,1,116,0,250,254,0,254,247,252,93,252,74,
252,49,253,5,254,170,254,254,255,98,0,80,0,253,255,210,254,62,254,85,253,182,252,196,252,141,252,130,252,119,252,39,253,78,253,240,252,114,252,232,251,241,250,213,250,159,250,121,250,108,
250,139,250,156,250,8,250,158,249,146,249,219,249,24,251,174,251,164,251,62,251,21,251,188,250,34,250,155,250,203,250,214,251,250,252,20,253,179,252,217,251,219,250,183,250,27,251,216,251,148,
252,104,252,217,252,146,252,191,252,252,251,196,251,234,251,153,252,34,253,215,253,75,254,11,0,141,0,71,1,159,1,187,1,29,2,181,2,175,2,227,2,61,3,84,3,204,2,180,2,250,
2,54,3,25,3,37,3,26,3,246,2,59,3,252,3,99,4,157,3,188,2,165,2,57,3,22,4,122,4,109,4,28,4,223,3,95,3,236,2,56,3,184,3,247,3,135,4,254,3,146,
3,76,3,211,2,55,2,199,1,44,2,89,3,99,3,161,3,74,3,41,2,70,1,201,0,165,0,208,0,44,1,204,0,56,1,2,1,85,1,42,2,179,2,207,2,10,2,72,1,65,
0,237,254,27,254,180,253,216,253,48,253,70,252,161,251,10,252,21,252,103,252,159,252,172,252,12,252,149,251,89,250,46,250,226,249,208,248,119,247,70,246,97,245,153,244,201,243,74,243,255,
242,236,242,199,242,33,242,111,241,163,240,198,239,24,239,73,239,154,238,40,238,64,238,138,238,8,238,109,237,45,236,223,234,164,233,193,233,229,234,242,234,221,233,7,233,83,232,62,233,79,
233,178,233,197,233,220,233,11,234,55,234,11,234,193,233,28,233,232,232,19,233,4,234,31,234,58,234,238,233,245,233,53,234,156,234,64,235,138,235,167,236,178,236,244,235,104,235,93,235,175,
235,108,236,39,237,227,237,11,239,61,240,246,240,255,240,18,241,176,240,157,240,91,240,213,240,53,241,111,242,67,243,110,243,71,243,14,243,238,242,5,243,195,243,252,244,232,245,203,245,84,
245,152,245,65,246,115,247,184,247,156,249,97,250,147,250,139,251,3,252,121,252,87,253,252,253,42,255,162,255,44,0,225,255,61,255,136,254,35,254,114,254,37,255,105,255,18,0,47,0,104,
255,15,255,235,254,36,254,72,253,97,252,48,252,210,251,28,252,225,252,153,252,57,251,137,250,47,251,46,251,19,252,182,252,211,252,26,253,28,253,219,252,45,253,75,253,247,252,121,252,77,
252,171,251,152,251,171,251,212,251,163,251,118,251,60,251,98,251,57,251,5,251,200,250,59,251,166,251,159,251,37,251,159,250,187,250,159,250,39,252,137,253,160,253,46,254,73,254,43,254,202,
254,156,255,235,255,8,0,91,0,134,0,55,0,88,0,221,255,220,255,94,0,203,255,207,255,129,255,15,0,216,0,77,2,112,3,191,3,30,4,72,4,47,4,240,3,82,4,233,4,167,
5,7,7,114,8,105,8,111,8,145,8,178,8,99,9,237,9,54,11,84,11,224,10,223,11,48,13,174,13,242,13,237,13,15,13,80,12,229,11,173,11,82,11,20,11,17,11,45,11,18,
11,57,12,64,13,113,14,114,15,165,15,41,16,233,16,227,16,24,16,223,15,196,15,108,15,130,15,25,15,241,14,115,14,214,13,49,13,220,13,0,15,91,15,217,15,157,15,202,14,156,
14,115,14,38,14,191,14,187,14,137,14,254,13,188,13,32,14,78,14,46,14,244,13,196,13,132,13,91,13,91,13,227,13,252,14,216,15,70,15,77,14,26,14,46,14,37,14,186,13,108,
13,180,13,38,14,4,14,66,13,175,11,186,10,223,10,223,10,141,10,213,10,223,10,15,11,191,11,35,12,206,12,66,13,201,12,135,12,71,12,67,11,120,10,96,10,1,10,83,9,98,
9,19,9,136,9,7,10,54,10,16,9,20,9,49,8,248,7,34,7,208,6,204,5,5,6,68,6,173,5,112,5,19,5,201,4,207,3,151,3,153,3,16,4,134,4,207,4,37,5,227,
4,132,4,211,3,82,3,241,2,119,2,144,1,114,1,160,0,209,255,173,255,141,255,91,254,241,253,102,253,202,252,115,252,67,252,150,252,152,252,58,252,38,252,30,252,216,251,130,251,80,
251,193,250,212,250,54,250,106,250,72,250,103,250,13,250,71,249,4,249,8,248,66,248,125,248,161,248,167,248,108,248,205,247,36,247,235,246,245,246,55,247,228,246,245,246,251,246,170,246,42,
246,120,245,92,245,36,245,107,245,88,245,179,245,255,245,69,246,104,246,81,246,233,245,16,245,23,245,148,244,82,244,118,244,75,244,64,243,177,242,19,243,70,243,76,242,158,241,219,240,208,
239,197,238,90,238,243,237,11,238,237,237,24,238,30,238,249,237,128,237,157,237,174,237,227,236,251,236,229,236,67,237,44,237,12,237,202,237,30,238,12,238,92,237,108,236,173,236,67,237,218,
237,93,238,38,240,162,240,147,240,226,240,199,241,126,242,151,242,242,241,107,241,176,241,120,241,170,241,19,242,247,241,65,242,99,242,205,242,55,243,17,244,226,244,191,244,44,244,106,243,157,
242,113,242,121,243,103,244,130,244,62,244,201,243,158,243,233,243,170,243,59,243,214,243,127,244,20,245,80,245,86,245,223,244,83,245,254,245,42,246,192,245,188,245,222,245,29,246,219,245,17,
246,250,246,213,247,112,247,121,247,61,248,170,248,107,248,131,248,193,248,182,248,94,249,41,250,215,250,103,251,176,251,155,251,223,251,94,252,44,253,192,253,81,254,170,254,199,255,92,0,141,
0,134,255,175,255,179,255,59,0,60,1,148,1,171,0,96,0,49,0,17,255,45,254,136,253,114,253,60,254,14,255,224,255,65,0,91,0,23,0,50,255,161,254,190,253,222,252,119,253,15,
254,111,254,239,254,87,255,143,255,96,255,196,254,170,254,190,254,13,0,7,0,11,0,2,0,87,0,173,0,238,1,165,2,165,1,4,1,42,0,55,0,246,0,146,1,170,1,210,1,11,
1,59,0,196,255,144,255,219,255,78,0,80,1,150,1,219,1,170,2,46,3,107,3,195,3,13,4,214,4,60,5,224,4,159,4,120,4,159,3,157,3,176,4,61,5,20,6,150,6,202,
7,132,8,13,9,144,9,37,10,106,10,38,11,108,11,73,11,84,11,194,11,222,11,117,12,239,12,58,13,4,14,233,14,41,15,146,15,140,15,92,15,15,16,126,16,4,17,132,17,42,
18,41,19,51,20,248,20,227,20,84,21,53,21,94,21,196,21,155,21,242,21,37,22,33,22,130,23,115,24,9,25,212,24,219,24,55,25,129,25,236,25,91,26,158,26,73,26,107,26,57,
27,21,27,25,27,160,26,21,26,49,26,79,26,221,26,217,26,6,28,218,28,92,28,232,27,186,27,76,27,126,27,239,27,101,28,87,28,139,28,55,28,36,28,149,27,61,27,254,26,131,
26,93,26,108,26,42,26,226,25,191,24,184,23,125,23,24,23,64,23,72,23,8,23,39,22,217,21,23,22,39,21,14,21,82,20,99,19,125,19,73,19,249,18,203,18,111,18,100,17,211,
17,93,18,2,18,57,17,52,16,107,15,109,15,250,14,50,14,142,13,185,12,12,12,89,12,181,12,139,12,70,12,102,11,8,11,32,11,171,10,148,10,75,9,101,8,138,7,92,7,5,
7,221,6,101,6,151,5,26,5,57,5,23,5,150,4,235,2,181,1,177,1,252,1,151,2,26,2,241,0,201,255,213,254,238,254,43,255,206,254,128,254,201,253,163,253,244,253,53,254,202,
253,206,253,210,253,198,253,230,253,109,253,2,252,157,251,69,251,130,251,219,251,146,251,253,250,232,250,180,250,16,250,156,249,236,249,68,250,159,250,116,250,210,249,149,249,126,249,201,249,161,
249,223,249,127,250,187,250,242,250,189,250,61,250,99,250,231,250,82,251,244,251,187,251,34,251,69,251,255,252,156,253,200,253,46,254,220,253,74,253,191,252,209,251,203,251,189,252,89,253,107,
253,5,253,64,253,174,253,4,254,206,253,199,253,248,253,147,253,205,253,202,254,227,254,167,254,75,255,214,255,89,255,91,255,188,255,166,255,218,255,168,255,211,255,141,0,214,0,89,0,104,
255,5,255,215,253,133,253,64,253,112,253,135,253,202,252,225,251,86,251,109,251,20,252,192,251,224,250,95,250,58,250,126,250,107,249,243,248,136,248,66,248,57,248,61,247,132,246,52,246,39,
246,197,245,34,245,182,244,39,244,83,243,126,242,23,242,213,241,218,240,152,239,118,239,252,238,63,238,173,237,237,236,203,235,46,235,47,234,135,233,253,232,10,233,26,232,232,230,162,230,84,
230,118,230,160,230,111,230,247,229,239,229,97,229,225,228,158,227,246,226,247,226,23,227,42,227,70,227,90,227,76,227,188,226,28,226,166,226,250,226,155,227,141,227,147,227,103,227,219,226,173,
225,175,224,143,224,183,225,149,226,117,227,126,227,228,227,211,227,74,227,59,227,139,227,203,228,194,229,48,230,196,230,91,231,47,232,83,233,153,233,68,234,96,235,19,236,35,236,182,236,224,
236,152,236,221,236,134,237,36,238,206,239,70,241,244,241,9,242,96,242,132,242,234,242,40,243,212,243,199,244,154,245,157,246,251,246,146,247,8,248,69,248,34,248,158,247,199,247,98,248,70,
249,35,250,63,251,95,252,120,252,220,252,110,253,241,253,193,253,55,253,184,252,25,253,227,253,40,254,176,254,181,254,147,254,167,254,210,254,72,255,136,254,233,254,23,255,15,255,23,0,214,
0,87,0,73,0,109,1,217,1,14,2,254,2,225,2,174,3,80,4,2,4,228,3,85,4,65,4,205,4,3,5,154,5,53,6,255,6,87,7,114,7,212,7,177,7,130,7,79,7,252,
7,201,8,82,9,188,9,177,9,166,9,117,10,11,11,101,11,54,12,94,13,158,13,39,14,172,13,65,14,143,15,108,16,248,16,136,17,184,17,20,18,112,18,243,18,0,19,69,19,92,
19,66,19,122,19,215,18,97,18,192,18,249,18,62,19,80,19,168,19,151,20,212,20,236,20,90,20,130,19,106,19,28,20,106,20,141,20,48,20,54,20,121,20,15,20,106,20,240,20,162,
21,238,21,159,21,95,21,34,21,100,20,53,19,145,18,113,18,232,18,170,18,83,18,221,17,203,16,148,15,93,15,86,15,183,15,220,15,219,15,81,16,65,16,40,16,172,15,222,14,66,
14,141,14,43,15,64,16,53,17,175,17,9,18,34,18,9,18,124,18,224,18,9,19,40,19,41,19,135,19,71,19,189,19,38,19,61,19,123,19,159,19,8,20,239,19,200,18,58,18,36,
18,228,17,192,17,16,18,243,17,213,17,28,18,125,18,212,18,99,18,22,18,63,18,188,17,154,17,230,16,100,15,130,14,202,13,204,13,14,13,99,12,44,12,84,12,149,11,167,10,118,
9,1,8,136,7,94,7,140,7,141,6,171,5,139,4,171,3,97,2,29,2,217,1,162,1,151,1,202,1,90,2,51,2,240,1,108,1,148,0,100,255,9,254,179,252,202,252,13,254,211,
254,138,254,227,253,166,253,61,253,31,252,4,251,3,250,234,249,240,249,251,249,241,249,249,249,184,249,82,249,24,249,20,249,239,248,19,249,155,248,29,248,50,247,132,246,92,246,108,246,211,
246,43,247,173,246,116,246,31,246,148,245,130,245,223,245,15,246,56,246,53,247,187,247,190,247,88,247,86,247,150,246,82,245,31,244,2,243,254,241,29,242,84,242,37,243,51,244,110,244,95,
245,73,246,119,246,171,246,245,246,118,246,165,246,156,246,60,246,104,246,23,247,149,247,205,247,94,247,0,247,81,247,32,248,109,249,102,250,19,251,198,251,227,251,111,251,120,251,134,251,122,
251,114,251,7,252,0,252,147,252,32,253,158,252,44,252,227,251,68,251,60,251,127,251,228,250,31,251,222,251,104,252,163,252,125,252,101,252,103,251,222,250,147,250,106,250,85,250,98,250,87,
250,32,250,133,250,20,250,33,250,93,250,218,250,70,251,171,251,7,252,6,252,137,251,202,250,171,250,17,251,118,251,21,252,22,252,49,252,230,251,84,252,120,252,191,252,108,252,84,252,107,
252,36,252,88,251,184,250,34,250,194,249,145,249,45,249,26,249,226,248,103,248,91,248,168,248,187,248,179,248,217,247,97,247,215,246,97,246,129,246,171,246,236,246,99,247,46,247,214,247,158,
247,104,247,119,246,35,245,227,244,220,244,253,244,240,244,128,244,110,244,62,244,0,244,28,244,27,244,173,243,91,243,227,242,187,242,93,243,147,243,180,243,94,244,5,245,226,244,116,244,25,
244,132,244,47,245,236,245,33,246,47,246,157,245,179,245,166,246,107,247,28,248,24,249,5,250,137,250,247,250,147,251,76,251,54,251,20,251,242,251,156,252,157,253,80,253,201,252,108,253,193,
253,134,253,247,253,51,254,248,254,143,255,132,0,108,1,137,2,173,3,147,4,168,4,218,4,24,4,185,3,131,4,27,5,174,4,224,4,207,4,2,4,222,3,42,4,210,4,246,5,5,
7,203,7,205,7,139,7,231,6,13,7,26,7,124,7,181,7,190,7,131,7,41,7,174,6,87,6,205,6,176,6,173,6,187,6,249,6,164,7,172,7,195,7,249,7,196,7,1,7,188,
6,82,6,124,6,142,6,55,6,178,5,178,5,225,4,91,4,233,3,94,3,129,3,9,3,181,3,5,4,187,3,99,3,220,2,189,2,50,2,121,1,88,1,149,1,64,2,190,2,232,
2,220,2,214,2,196,2,187,1,39,1,77,1,187,0,250,255,85,255,119,254,202,253,99,253,166,252,251,251,223,251,207,251,80,251,177,250,77,250,74,250,16,250,112,249,186,248,204,247,84,
247,214,246,126,246,161,246,64,247,115,247,34,247,84,246,225,245,104,245,81,245,193,245,80,246,78,247,93,248,16,249,32,249,13,249,244,248,78,249,104,249,156,249,132,249,210,248,67,248,191,
248,77,249,5,250,225,250,135,250,132,250,200,250,150,251,209,251,61,252,110,252,232,252,157,253,23,254,128,254,140,254,10,255,98,0,199,0,51,1,187,0,22,0,255,255,245,0,221,1,216,
2,60,3,91,3,117,3,23,3,8,2,40,1,189,0,14,1,98,1,142,1,183,1,8,2,179,1,239,1,203,1,105,1,146,1,156,1,22,2,59,2,48,2,39,2,52,2,189,1,104,
1,126,1,211,1,141,1,225,1,2,2,220,1,211,1,10,1,63,0,69,0,135,0,64,0,253,255,5,255,92,254,21,254,113,253,51,253,230,252,140,252,65,252,255,251,58,251,185,250,68,
250,215,249,137,249,129,249,155,249,140,249,68,249,73,249,32,249,29,249,209,248,94,248,205,247,111,247,220,246,150,246,72,246,105,245,171,244,23,244,201,243,16,244,127,244,183,244,59,244,4,
243,62,242,23,242,71,242,60,242,46,242,183,241,38,241,136,240,235,239,169,239,29,239,191,238,226,238,73,239,33,240,191,240,224,240,181,240,117,240,96,240,51,240,198,239,8,240,185,240,176,
241,98,242,27,242,133,241,202,241,104,242,38,243,148,244,137,245,1,246,32,246,119,246,36,246,240,245,159,246,149,247,255,247,33,249,229,249,244,249,173,249,137,249,89,249,72,250,107,251,168,
252,69,253,83,254,146,255,1,1,2,2,125,2,84,3,151,3,107,3,100,3,54,3,3,4,35,5,59,6,180,7,179,8,74,9,229,8,159,8,96,8,47,8,241,7,213,7,53,8,2,
9,75,10,97,11,96,11,92,11,91,11,60,11,9,11,223,10,182,10,32,10,224,9,168,9,151,9,170,9,127,9,49,9,53,9,54,9,196,9,113,10,103,10,101,10,25,10,0,10,94,
10,99,10,130,10,135,10,54,10,45,9,57,8,43,7,200,6,43,6,167,5,4,6,108,6,206,6,165,6,99,6,156,5,109,5,152,5,182,5,193,5,26,6,171,5,72,5,161,4,29,
4,217,3,2,4,24,4,60,4,109,5,202,5,255,5,105,6,199,5,139,5,221,5,126,5,249,4,82,4,111,3,83,3,214,3,114,4,244,4,157,5,218,5,167,5,126,5,85,6,191,
6,165,6,119,7,240,7,205,7,125,7,29,7,23,7,217,7,50,8,24,8,227,7,223,7,202,7,125,7,63,8,181,8,173,9,66,10,143,10,140,10,157,10,193,10,51,10,253,9,63,
10,83,10,66,10,215,10,158,10,34,11,174,11,229,11,203,11,40,12,67,12,53,12,142,12,20,13,16,13,152,13,49,13,109,12,157,11,123,10,91,10,92,10,122,10,199,10,102,11,74,
11,16,11,159,10,116,10,255,9,217,9,99,9,166,9,241,9,90,10,123,10,44,10,209,9,90,9,197,8,241,8,27,9,82,8,56,7,66,6,213,5,212,5,252,5,47,6,233,5,234,
5,96,5,74,5,32,5,203,4,7,5,19,5,112,4,21,4,18,4,57,3,189,2,174,2,32,2,169,1,88,1,241,0,74,0,233,255,251,254,231,253,91,253,76,253,67,253,23,253,139,
252,112,252,45,252,172,251,121,251,3,251,167,250,202,249,52,249,56,249,0,249,12,249,7,249,171,248,64,248,105,248,76,248,139,247,245,246,237,246,62,247,127,247,217,247,201,247,255,247,159,
248,188,248,171,248,42,249,252,248,212,248,65,248,213,247,194,247,166,247,55,247,33,247,143,247,188,247,95,247,11,247,186,246,117,246,242,245,123,246,7,247,168,247,172,248,227,248,30,248,170,
247,183,247,137,247,87,248,192,248,163,248,42,248,108,247,216,246,146,247,235,247,254,247,233,247,19,248,8,248,32,248,102,248,221,248,64,249,207,249,244,249,180,249,225,249,84,249,18,249,242,
248,128,248,224,247,31,248,86,248,96,248,225,248,63,249,107,249,108,249,179,249,150,250,40,251,53,252,204,252,122,252,16,252,103,251,29,251,74,251,206,250,24,251,98,251,138,251,124,251,174,
251,112,251,56,251,128,251,58,252,53,252,118,252,130,252,236,251,106,251,44,251,192,250,36,251,36,251,163,250,100,250,167,250,205,250,25,251,54,251,22,251,66,251,99,251,44,251,218,250,194,
250,51,251,35,251,247,250,170,250,167,250,32,251,41,251,58,251,81,251,80,251,220,250,140,250,165,250,238,250,170,251,14,253,91,253,67,253,108,253,111,253,248,252,204,252,171,252,241,252,153,
253,25,253,210,252,75,252,186,252,181,252,212,252,131,253,113,254,7,255,135,255,218,255,222,255,242,255,201,255,170,255,219,255,202,255,133,255,121,255,168,255,157,255,135,255,10,0,35,0,56,
0,100,0,198,0,154,1,209,2,140,3,209,3,183,3,118,3,46,3,204,3,163,4,221,4,151,5,43,6,185,6,110,7,61,8,187,8,240,8,84,9,26,9,165,9,237,10,26,12,96,
12,113,12,162,12,12,13,46,13,10,13,133,12,59,12,41,12,252,11,219,11,227,11,88,12,250,12,183,13,252,13,132,14,236,14,11,15,215,14,234,14,96,15,152,15,184,15,70,14,169,
13,253,13,163,14,165,14,82,14,19,14,234,13,213,13,23,14,255,13,179,13,102,13,186,13,161,13,251,13,145,14,10,14,107,13,233,12,80,12,234,10,176,9,104,9,203,9,72,11,237,
11,138,12,64,13,63,13,93,12,116,12,89,11,108,11,225,10,1,11,140,10,13,10,254,9,141,9,14,10,127,10,97,10,145,11,149,11,122,11,51,11,165,10,12,11,51,10,85,10,212,
9,72,9,39,10,31,10,254,9,49,10,117,10,178,9,12,10,62,11,53,11,171,11,241,11,249,11,107,12,138,12,56,12,55,12,229,12,243,11,212,11,49,12,30,13,101,13,144,13,15,
13,199,12,194,12,185,12,43,13,106,13,162,12,225,12,222,12,73,13,101,14,129,15,219,15,27,16,167,15,169,15,211,15,170,15,82,15,134,14,192,13,5,13,157,12,123,12,88,12,213,
12,186,12,212,12,173,12,189,12,67,13,255,13,250,13,247,12,217,11,204,10,94,10,171,10,55,10,248,9,246,9,155,9,246,8,200,8,10,9,141,8,149,8,108,7,222,6,174,6,167,
6,244,5,158,5,237,4,119,4,158,4,229,3,204,3,223,3,213,3,35,3,69,2,236,1,42,2,157,1,143,1,19,1,66,0,158,0,63,0,198,254,50,254,199,253,137,253,75,253,40,
253,131,252,177,251,29,251,117,250,255,249,144,249,238,248,27,248,60,247,167,246,71,246,208,246,142,245,5,245,212,244,245,243,214,243,67,244,144,243,196,243,94,244,166,243,34,243,84,242,204,
241,68,241,115,241,117,241,137,241,139,241,98,241,248,241,241,241,160,241,93,241,36,241,199,240,100,240,140,239,108,238,223,237,238,236,168,237,28,238,133,238,148,238,136,238,81,238,109,237,80,
236,255,235,231,235,166,236,230,236,18,236,228,235,55,235,246,234,12,235,22,235,7,235,156,234,113,234,80,234,156,233,202,232,238,231,231,231,98,232,129,232,139,232,163,232,116,232,22,232,205,
232,44,233,65,233,135,233,58,233,73,232,131,231,177,230,66,230,131,230,255,230,65,231,37,232,192,232,159,233,92,234,17,235,134,235,254,235,63,236,56,236,228,236,65,238,237,238,61,239,119,
239,28,240,156,240,79,241,163,241,50,242,73,243,31,244,249,244,49,245,81,246,12,247,158,247,107,248,239,248,61,249,23,250,172,250,58,251,79,252,29,253,70,253,185,253,87,254,138,254,108,
255,9,0,225,0,64,1,159,1,120,2,113,3,252,3,148,4,154,4,165,4,0,4,72,4,146,4,9,5,57,5,147,5,3,6,246,5,98,6,51,6,17,6,35,6,15,6,30,6,80,
6,180,5,139,5,196,5,133,6,159,7,135,7,181,7,179,7,79,8,109,8,63,8,195,7,177,6,61,6,78,5,211,4,90,4,159,3,174,3,248,3,191,3,209,3,210,3,117,3,152,
3,111,4,169,4,255,4,121,5,21,5,51,5,8,5,3,4,159,3,56,3,0,3,29,3,210,2,5,2,156,1,30,1,170,0,186,0,244,0,117,1,213,1,97,1,232,0,220,0,130,
1,140,1,75,1,232,0,217,0,24,0,158,255,17,0,51,0,74,0,143,0,206,0,5,1,232,0,87,1,137,1,224,1,167,2,168,2,234,2,119,3,196,3,3,4,101,4,141,4,132,
4,94,4,105,4,135,4,102,4,83,4,176,4,229,4,149,5,202,5,102,6,9,7,112,7,40,7,69,7,129,7,27,7,84,7,27,7,139,6,246,5,141,5,197,5,176,6,110,7,115,
8,223,8,38,9,22,9,14,9,139,8,12,9,31,10,95,10,191,9,165,8,26,8,240,7,240,7,155,8,182,8,184,8,241,8,249,8,60,9,159,9,208,9,169,9,225,9,2,10,146,
10,54,11,165,11,111,11,114,11,57,12,117,12,142,12,32,13,241,12,119,13,214,13,36,14,63,14,155,14,202,14,131,15,89,16,210,16,207,16,13,17,27,17,196,16,75,16,177,15,37,
15,157,14,61,14,251,13,147,13,191,13,215,13,10,14,242,13,188,13,251,13,7,15,232,15,76,16,18,16,201,15,12,16,237,15,82,15,198,14,102,14,25,14,180,13,206,13,237,13,156,
13,247,13,123,14,58,15,67,15,224,14,84,14,131,13,255,12,170,12,153,11,200,10,174,9,125,8,204,7,110,7,202,6,237,5,126,5,58,5,40,5,106,5,226,5,14,6,202,5,68,
5,200,4,225,3,5,3,110,2,80,1,170,0,194,255,9,255,100,254,197,253,109,253,13,253,233,252,101,252,203,251,14,251,94,250,142,249,200,248,230,247,126,247,7,247,33,247,93,247,59,
247,19,247,252,246,112,246,66,246,46,246,212,245,189,245,218,245,78,245,121,244,232,243,118,243,135,243,209,243,228,243,179,243,191,243,229,243,87,243,9,243,41,243,181,242,248,242,3,243,252,
242,24,243,246,242,61,242,49,242,189,242,149,242,73,242,87,242,47,242,155,242,68,243,229,243,46,244,164,243,71,243,189,242,202,242,141,242,185,241,247,240,170,240,6,240,126,239,46,239,31,
239,34,239,208,238,247,238,9,239,44,239,153,239,57,240,21,240,112,240,253,240,5,241,218,240,24,241,201,240,227,240,69,241,69,241,170,241,51,242,110,242,200,242,109,242,14,242,218,241,235,
241,58,242,95,242,112,242,28,242,228,241,172,241,254,240,153,240,159,240,127,240,198,240,54,241,193,240,104,240,204,240,24,241,82,241,158,241,116,241,136,241,153,241,187,241,112,241,107,241,73,
241,96,241,133,241,41,241,24,241,52,241,251,240,86,240,196,239,134,239,145,239,232,239,178,239,30,240,22,240,149,239,59,239,42,239,72,239,227,239,172,239,107,239,251,239,221,240,176,241,62,
242,95,242,111,242,163,242,145,242,216,242,134,243,21,244,66,244,51,244,60,244,205,244,71,245,200,245,56,246,131,246,40,247,158,247,144,247,222,247,213,247,148,248,191,249,87,250,124,250,186,
250,126,251,220,251,98,252,74,253,144,253,107,253,153,253,157,253,151,253,240,253,7,254,10,254,158,254,253,254,160,255,137,0,135,1,47,2,128,2,169,2,208,2,143,2,76,2,223,1,221,
1,67,2,150,2,211,2,240,2,42,3,8,3,251,2,39,3,128,3,70,4,175,4,144,4,153,4,147,4,155,4,62,5,87,5,124,5,120,5,253,4,238,4,122,5,90,5,69,5,132,
5,85,5,172,5,92,6,153,6,111,6,168,5,22,5,63,4,116,3,3,3,52,2,129,1,9,1,120,0,84,0,49,0,169,0,186,0,53,1,229,1,127,2,147,2,200,2,30,3,252,
2,240,2,200,2,146,2,80,2,251,1,214,1,11,2,132,2,9,3,48,3,16,3,192,2,97,2,81,2,3,2,40,2,71,2,125,2,112,2,210,2,20,3,107,3,72,4,146,4,0,
4,61,4,36,4,133,4,219,4,239,4,148,6,208,7,103,8,172,8,105,8,158,7,205,7,39,8,129,8,240,8,156,9,18,10,98,10,166,10,126,11,219,11,139,11,220,11,247,11,186,
11,182,11,168,11,123,11,136,11,177,11,192,11,174,12,98,13,210,13,103,14,223,14,221,14,53,15,112,15,140,15,206,15,14,16,20,16,120,16,198,16,205,16,229,16,250,16,143,16,98,
16,169,16,121,16,89,16,248,15,58,16,58,16,23,16,64,15,56,15,119,15,13,16,146,16,198,16,163,16,66,16,163,15,85,15,47,15,179,15,30,16,220,15,145,15,214,15,171,15,10,
15,183,14,70,14,121,13,179,12,165,12,204,11,139,11,238,10,84,10,43,10,202,9,24,9,128,8,142,7,232,6,2,6,176,5,254,5,4,6,210,5,231,5,121,5,160,4,194,4,186,
4,163,4,142,4,0,4,2,4,24,4,55,3,168,2,141,2,169,2,114,2,254,1,82,1,189,0,96,1,207,1,174,1,95,1,177,0,208,255,168,254,160,253,71,253,222,252,66,252,192,
251,33,251,44,250,85,249,191,248,6,248,205,247,156,247,137,247,39,247,220,246,164,246,56,246,45,246,12,246,201,245,135,245,150,245,86,245,224,244,133,244,88,244,255,243,194,243,162,243,30,
243,28,243,169,243,82,243,197,242,155,242,215,241,114,241,118,241,179,241,215,241,224,241,93,241,22,241,73,241,59,241,234,241,106,242,27,243,165,243,229,243,75,244,240,244,5,245,64,245,63,
245,213,244,164,244,92,245,136,245,224,245,138,245,8,245,7,245,18,245,63,245,92,245,174,245,203,245,66,246,20,247,156,247,248,247,75,248,14,248,183,247,124,247,92,247,55,247,47,247,86,
247,56,247,110,247,223,247,251,247,60,248,171,248,195,248,125,249,105,249,82,249,13,249,63,248,196,247,74,248,157,248,125,248,94,248,51,248,199,247,170,247,206,247,85,248,46,249,197,249,118,
250,250,250,12,251,102,251,5,251,191,250,81,250,35,250,23,250,60,250,143,249,36,249,212,248,233,248,212,249,35,250,208,249,233,249,64,250,22,250,0,250,82,250,171,250,230,250,139,250,77,
250,197,249,164,249,113,249,224,248,185,248,250,248,233,248,102,249,39,250,223,250,101,251,152,251,164,251,240,251,4,252,54,252,59,252,33,252,180,251,102,251,134,251,191,251,175,251,245,251,27,
252,26,252,187,252,82,253,107,253,3,254,196,254,72,255,40,255,126,255,210,255,45,0,217,0,91,1,81,1,254,0,232,0,114,0,96,0,160,0,44,1,126,1,71,1,224,1,116,2,218,
2,5,3,144,2,79,2,253,1,234,1,3,2,150,1,147,1,77,2,8,3,108,3,175,3,135,3,251,2,251,2,68,3,62,3,228,2,77,3,127,3,84,3,123,3,80,3,103,3,33,
4,117,4,98,4,32,4,148,3,68,3,9,3,104,3,145,3,224,3,32,4,11,4,232,3,250,3,93,4,187,4,55,5,182,5,199,5,27,6,105,6,104,6,140,6,163,6,198,6,190,
6,238,6,199,6,141,6,211,6,53,7,132,7,20,8,78,8,210,8,152,9,10,10,253,9,189,9,30,9,154,8,176,8,31,9,155,9,81,10,211,10,231,10,138,11,92,12,66,12,52,
12,177,12,46,13,120,13,205,13,8,14,228,13,205,13,236,13,252,13,96,14,32,15,233,15,107,16,74,16,174,15,126,15,61,15,39,15,53,15,245,14,169,14,137,14,72,14,160,13,37,
13,90,13,38,13,233,12,222,12,121,12,243,11,181,11,56,11,112,10,148,10,131,10,121,10,239,10,137,11,221,11,44,12,69,12,219,11,134,11,112,11,96,11,19,11,237,10,217,10,59,
10,135,9,1,9,120,8,152,8,62,8,56,8,125,8,194,8,186,8,89,8,213,7,249,6,153,6,105,6,189,5,77,5,50,5,56,5,70,5,157,5,49,5,12,5,221,4,17,5,24,
5,96,5,147,5,186,5,171,5,118,5,233,4,134,4,117,4,58,4,235,3,140,3,23,3,241,2,158,2,109,2,78,2,46,2,164,1,23,1,194,0,130,0,8,0,142,255,45,255,162,
254,52,254,229,253,235,253,242,253,188,253,135,253,166,253,42,254,13,254,216,253,127,253,140,253,182,253,29,254,175,253,120,253,95,253,210,252,240,252,66,253,114,253,113,253,130,253,73,253,142,
252,21,252,17,252,124,252,132,252,195,252,232,252,230,252,231,252,196,252,143,252,98,252,154,251,76,251,87,251,39,251,11,251,71,251,55,251,4,251,231,250,231,250,83,250,104,250,217,250,76,
251,157,251,234,251,181,251,52,251,252,250,160,250,212,250,226,250,4,251,125,250,230,249,125,249,138,249,177,249,192,249,9,250,13,250,42,250,81,250,18,250,254,249,231,249,174,249,165,249,241,
249,223,249,200,249,83,249,7,249,41,249,150,249,11,250,212,250,180,251,28,252,74,252,122,252,128,252,124,252,117,252,110,252,3,252,210,251,115,251,92,251,157,251,153,251,167,251,159,251,167,
251,85,251,135,251,69,251,133,251,179,251,10,252,109,252,240,252,153,253,104,253,84,253,241,252,121,252,87,252,120,252,188,252,160,252,119,252,1,252,236,251,71,252,203,252,12,253,96,253,251,
252,210,252,11,252,225,251,56,252,64,252,84,252,14,252,190,251,64,251,189,250,15,250,96,250,61,251,132,251,237,251,24,252,111,252,240,252,84,253,141,253,135,253,43,253,215,252,57,252,250,
251,129,251,73,251,152,251,150,251,179,251,182,251,122,251,181,251,11,252,126,251,247,250,199,250,248,250,72,251,161,251,231,251,184,251,93,251,190,250,38,250,67,250,65,250,24,250,171,249,113,
249,119,249,170,249,176,249,178,249,203,249,150,250,232,250,19,251,88,251,67,251,203,250,86,250,83,250,83,250,103,250,178,250,234,250,231,250,219,250,208,250,74,251,135,251,178,251,255,251,144,
252,132,252,223,251,45,251,217,250,9,251,77,251,157,251,149,251,66,252,90,252,33,252,169,252,231,252,142,253,144,253,166,253,229,253,79,254,108,254,58,254,37,254,92,254,138,254,175,254,186,
254,93,255,134,255,11,0,212,0,135,0,80,0,18,0,70,0,158,0,50,1,197,1,31,2,111,2,141,2,158,2,69,3,158,3,198,3,81,4,168,4,235,4,38,5,7,5,220,4,67,
5,133,5,183,5,230,5,46,6,190,5,61,5,30,5,81,5,129,5,238,5,115,6,163,6,243,6,81,7,14,7,74,6,73,6,222,5,50,6,66,6,167,6,242,6,81,7,90,7,230,
6,209,6,197,6,116,6,89,6,13,6,10,6,172,6,194,6,82,6,163,6,249,6,64,7,199,7,13,8,2,8,11,8,249,7,241,7,16,8,222,7,183,7,142,7,26,8,76,8,123,
8,149,8,158,8,148,8,104,8,106,8,3,8,42,8,65,8,39,8,119,8,144,8,28,8,172,7,193,7,237,7,160,7,111,7,217,6,190,6,242,6,226,6,135,6,15,6,129,5,91,
5,180,5,200,5,162,5,218,4,167,4,62,5,109,5,41,5,30,5,20,5,211,4,193,4,104,4,223,3,157,3,77,3,86,3,104,3,20,3,80,3,157,3,135,3,127,3,116,3,16,
3,129,2,74,2,204,1,106,1,70,1,136,1,60,1,194,0,166,0,119,0,28,0,182,255,79,255,150,255,134,255,248,255,148,0,166,0,207,0,207,0,99,0,193,255,179,255,109,255,220,
254,229,254,155,254,74,254,184,253,160,253,62,253,12,253,247,252,205,252,90,252,121,252,18,253,124,253,116,253,8,253,41,252,153,251,156,250,119,250,74,250,77,250,154,250,18,251,18,251,237,
250,24,251,253,250,52,251,78,251,67,251,15,251,249,250,60,251,201,251,75,252,247,251,144,251,122,251,89,251,166,251,156,251,193,251,180,251,165,251,203,251,198,251,250,251,126,252,61,252,84,
252,49,252,196,251,169,251,154,251,184,251,25,252,109,252,217,252,31,253,29,253,101,253,132,253,54,253,195,252,124,252,130,252,163,252,66,252,31,252,78,252,67,252,30,252,213,251,53,251,20,
251,46,251,79,251,171,251,22,252,140,252,239,252,7,253,220,252,48,253,45,253,55,253,93,253,47,253,8,253,89,253,46,253,3,253,98,253,124,253,76,253,149,253,68,253,215,252,54,253,158,
253,213,253,67,254,252,253,133,253,73,253,247,252,69,253,143,253,70,253,241,252,252,252,151,252,215,251,140,251,120,251,191,251,224,251,95,252,150,252,68,253,222,253,253,253,27,254,49,254,34,
254,0,254,255,253,237,253,88,254,194,254,72,255,159,255,210,255,87,0,83,0,45,0,27,0,136,0,190,0,224,0,199,0,138,0,214,0,44,1,53,1,125,1,58,2,144,2,234,2,255,
2,17,3,116,3,29,4,87,4,150,4,243,4,83,5,36,5,239,4,137,4,53,4,76,73,83,84,68,0,0,0,73,78,70,79,73,67,82,68,12,0,0,0,49,57,57,56,45,48,56,
45,50,52,0,0,73,83,70,84,36,0,0,0,83,111,117,110,100,32,70,111,114,103,101,32,52,46,48,32,40,108,105,98,115,110,100,102,105,108,101,45,49,46,48,46,51,49,41,0,105,
100,51,32,66,0,0,0,73,68,51,3,0,0,0,0,0,56,84,88,88,88,0,0,0,25,0,0,0,83,111,102,116,119,97,114,101,0,83,111,117,110,100,32,70,111,114,103,101,32,52,
46,48,84,68,82,67,0,0,0,11,0,0,0,49,57,57,56,45,48,56,45,50,52,};
            return mdindicator_bytes;
        }
        public static byte[] GetMDZoomAudioAsBytes()
        {
byte[] mdzoom_bytes = {82,73,70,70,22,100,0,0,87,65,86,69,102,109,116,32,16,0,0,0,1,0,1,0,34,86,0,0,68,172,0,0,2,0,16,0,100,97,116,97,92,99,0,0,136,0,190,0,224,
0,199,0,138,0,214,0,44,1,53,1,125,1,58,2,144,2,234,2,255,2,17,3,116,3,29,4,87,4,150,4,243,4,83,5,36,5,239,4,137,4,53,4,203,3,218,3,172,3,197,
3,203,3,232,3,207,3,94,3,18,3,63,3,61,3,31,3,242,2,235,2,7,3,8,3,73,3,29,3,196,2,212,2,252,2,223,2,52,3,69,3,77,3,85,3,145,3,112,3,10,
3,152,2,133,2,162,2,149,2,137,2,132,2,85,2,233,1,78,2,153,2,129,2,135,2,214,2,147,3,79,4,10,5,71,5,106,5,183,5,225,5,7,6,81,6,134,6,225,5,242,
5,23,6,208,5,227,5,1,6,218,5,200,5,28,6,73,6,119,6,90,6,183,5,113,5,109,5,112,5,182,5,39,6,48,6,64,6,252,5,192,5,5,6,63,6,38,6,41,6,134,
6,178,6,139,7,241,7,9,8,103,8,200,8,52,9,249,8,36,9,73,9,61,9,111,9,146,9,78,9,210,8,208,8,59,9,251,9,172,10,218,10,79,11,215,11,193,11,26,11,230,
10,247,10,210,10,0,11,92,11,125,11,195,11,163,11,67,11,168,11,237,11,80,12,246,12,199,13,204,13,199,13,111,13,115,12,3,12,245,11,158,12,31,13,180,13,185,13,209,13,223,
13,136,13,124,12,118,11,31,11,115,10,59,10,77,10,100,10,113,10,31,10,160,9,194,8,245,7,32,7,176,6,185,6,238,6,205,6,205,6,233,6,180,6,154,6,64,6,231,5,90,
5,225,4,193,4,230,4,117,4,232,3,11,3,94,2,6,2,99,1,11,1,23,1,7,1,155,0,218,255,154,254,32,254,13,254,205,253,209,253,176,253,2,253,190,252,235,252,180,252,123,
252,89,252,86,252,77,252,53,252,14,252,187,251,94,251,58,251,16,251,217,250,237,250,30,251,165,250,88,250,41,250,97,249,246,249,22,250,60,250,199,250,139,250,90,250,56,250,192,249,140,
249,244,248,189,248,17,248,4,248,35,248,130,248,107,248,109,247,31,247,90,247,109,248,181,248,127,247,120,246,99,246,58,246,227,244,141,245,59,245,185,245,167,245,88,246,74,245,182,244,241,
244,129,244,71,245,167,245,149,245,189,246,145,245,170,243,226,238,238,243,19,244,122,242,236,243,69,229,155,236,23,32,183,249,159,239,216,253,70,243,34,214,29,231,100,242,231,244,55,245,190,
246,186,218,88,248,134,250,189,243,219,2,125,242,5,14,197,252,49,246,108,5,191,251,178,224,199,226,87,240,80,247,184,233,4,220,33,248,34,26,233,247,87,14,249,255,171,219,240,245,247,
255,29,249,215,9,199,6,211,247,204,237,227,245,64,4,38,235,252,236,98,233,133,244,196,233,22,207,10,240,18,18,23,254,194,243,98,249,161,2,116,246,235,254,106,245,82,249,7,8,3,
243,94,230,254,247,181,244,170,243,75,226,126,229,166,253,64,249,180,246,227,242,93,237,125,2,24,251,67,245,216,241,43,242,170,8,139,252,64,244,246,254,108,9,219,231,207,214,120,243,108,
247,28,244,233,251,142,237,103,250,116,254,31,244,105,245,136,253,31,248,182,249,214,249,199,255,187,247,188,0,120,0,18,249,155,255,185,255,186,234,175,233,165,255,35,251,227,241,130,242,27,
244,231,239,218,250,220,251,44,3,103,19,47,11,35,253,82,253,199,254,75,254,125,246,88,246,113,254,93,253,157,2,83,251,116,240,181,252,33,1,70,2,205,8,2,8,203,10,165,6,14,
0,215,249,53,0,10,2,212,254,94,5,5,12,219,12,195,14,167,7,182,4,153,4,113,252,24,14,202,17,179,7,216,7,244,0,82,1,145,4,164,10,27,7,196,11,113,19,102,16,114,
19,109,15,206,10,175,9,154,4,200,5,8,15,26,11,254,11,3,8,202,11,220,15,103,12,46,12,73,9,34,8,251,18,27,18,158,12,238,13,219,15,18,10,254,8,148,12,63,12,7,
9,198,8,20,11,166,11,254,10,244,11,163,9,33,7,87,12,72,12,254,12,249,16,62,18,213,18,125,20,255,15,13,13,22,10,139,5,86,8,64,14,128,14,52,12,229,8,235,5,146,
10,37,13,33,15,171,19,247,20,118,21,26,18,4,13,33,10,52,11,24,8,89,8,63,11,99,11,27,6,216,5,168,3,188,8,47,11,227,11,231,13,189,15,18,14,66,10,46,7,47,
5,215,5,1,9,127,9,208,9,124,9,86,7,82,10,243,8,254,7,154,7,157,5,109,8,106,12,58,9,29,7,9,6,112,4,174,6,156,7,112,6,101,8,89,10,19,9,212,7,116,
6,25,6,141,5,131,4,221,4,118,5,148,4,104,2,118,255,116,251,172,254,81,2,226,1,142,5,216,9,24,10,187,4,251,1,166,2,189,2,214,255,204,255,109,255,87,255,159,255,122,
251,227,248,199,252,131,254,197,254,233,254,229,253,124,254,84,254,28,253,237,252,224,253,66,252,129,250,237,251,25,253,28,254,39,254,5,253,29,253,80,252,118,249,5,249,230,248,98,249,55,
250,9,252,64,255,171,0,66,1,201,255,229,251,155,251,103,252,17,255,247,253,191,252,188,249,212,248,42,249,147,247,98,247,167,250,174,251,246,252,35,254,245,253,245,250,100,247,135,243,213,
244,85,248,143,250,253,248,89,248,4,247,10,243,207,242,185,247,89,248,182,246,168,247,6,248,192,249,137,247,194,244,100,245,192,250,221,252,214,248,90,247,180,246,82,249,12,252,16,249,10,
247,60,247,170,249,22,251,239,248,153,245,73,246,83,250,198,252,41,251,1,248,84,245,130,244,106,245,215,242,94,243,25,245,153,247,172,248,194,247,224,247,185,245,214,244,74,244,232,242,117,
242,173,242,53,244,112,241,133,241,16,246,170,244,148,242,150,242,111,253,92,248,169,219,217,251,75,246,242,242,144,228,209,228,231,224,243,233,8,241,205,243,77,14,246,239,237,2,16,235,199,
240,22,234,105,24,149,217,76,247,52,242,188,11,140,206,233,251,18,4,228,224,60,230,155,248,227,31,223,191,10,10,212,242,85,242,254,234,156,14,208,216,1,239,247,239,124,243,74,206,4,
227,155,243,165,243,117,221,127,207,234,246,230,234,12,252,235,240,39,238,123,244,106,11,182,1,199,245,189,4,20,247,102,226,23,247,15,244,156,242,159,242,142,247,215,235,202,248,49,247,108,
254,63,235,131,9,44,245,69,246,82,242,49,5,253,241,126,227,152,235,130,248,197,248,194,235,180,249,1,230,81,245,28,246,197,243,32,240,32,244,136,251,113,250,238,255,125,2,110,239,53,
244,250,244,129,1,90,2,160,4,136,242,107,239,123,251,194,255,255,237,185,228,189,245,43,248,66,249,116,251,6,240,114,238,188,254,87,252,229,251,83,248,238,1,67,245,237,252,37,253,178,
11,204,247,220,3,79,2,204,253,12,243,26,239,41,1,26,248,125,2,240,3,44,252,5,243,223,14,242,7,202,0,226,2,65,24,60,15,123,22,54,5,112,4,60,1,72,16,212,0,184,
253,170,3,15,18,246,26,8,6,97,13,100,3,245,0,92,225,55,231,143,249,171,9,139,7,84,3,145,252,247,10,58,19,116,11,202,9,182,38,175,56,246,27,157,14,13,10,241,7,108,
12,114,22,6,3,24,7,236,16,16,36,204,35,161,34,25,23,79,13,113,7,25,4,6,16,140,18,220,14,233,16,104,23,52,11,6,4,219,3,76,14,76,24,208,38,70,25,212,26,106,
19,198,10,21,7,92,10,197,15,195,13,109,14,237,21,23,25,164,20,177,11,172,10,61,15,184,11,148,8,18,253,118,4,198,14,38,16,154,8,192,3,145,5,22,13,141,13,235,13,152,
24,26,34,41,25,13,13,36,7,214,7,78,16,159,18,128,13,101,10,30,18,209,22,248,20,105,16,165,10,221,7,229,4,166,5,230,9,25,7,67,11,111,22,51,30,176,18,33,14,152,
7,212,6,114,2,141,1,230,0,39,5,0,6,99,0,167,0,174,252,105,0,74,5,1,5,223,3,231,255,238,4,235,5,198,0,218,252,73,248,19,246,106,251,229,1,186,6,10,16,187,
18,93,14,83,2,134,255,153,255,204,3,166,2,93,253,240,252,135,4,55,12,228,12,252,6,70,255,211,248,39,249,97,249,68,243,34,248,128,250,89,248,166,241,243,243,120,248,128,247,37,
248,151,243,40,241,236,241,204,248,138,247,40,243,231,228,233,218,255,233,1,243,214,246,50,245,254,247,182,247,181,247,81,245,38,244,217,237,115,236,149,232,125,241,1,247,157,250,7,255,200,
254,139,248,170,244,72,242,255,232,228,235,210,239,138,243,171,246,207,241,170,239,160,245,117,247,91,246,8,244,80,247,52,253,160,254,0,250,111,243,139,241,214,247,204,249,211,244,104,247,179,
250,5,251,167,255,184,253,231,251,226,243,8,237,56,238,211,243,58,253,119,250,134,249,252,1,136,8,67,6,65,255,202,248,1,249,87,0,190,0,144,254,164,252,40,253,225,246,27,247,93,
252,208,252,230,254,28,2,84,2,136,2,197,0,130,253,71,252,212,1,200,252,116,249,223,252,238,255,192,2,248,3,94,2,57,251,131,254,140,253,208,251,194,255,13,1,106,255,230,254,203,
255,186,254,23,253,12,253,173,254,248,2,199,6,33,3,96,2,112,0,72,255,149,254,96,250,244,253,163,255,87,1,180,5,86,4,220,255,235,252,211,253,155,2,23,6,188,8,69,12,181,
8,46,1,212,249,141,249,141,251,223,250,232,255,8,3,26,7,119,14,238,14,44,9,244,1,138,252,70,247,128,2,200,0,98,2,143,1,18,0,141,3,52,1,77,0,230,2,91,3,255,
254,77,0,251,0,194,4,237,0,212,0,97,2,214,4,240,1,140,2,35,8,253,15,253,16,38,10,9,4,81,2,30,0,65,249,232,250,231,1,216,2,171,12,92,21,57,22,175,8,211,
2,170,0,88,248,242,247,49,247,88,255,187,3,49,2,16,11,97,14,112,10,69,7,254,2,221,3,45,9,165,8,7,7,222,4,1,5,201,0,213,253,240,250,213,2,100,7,120,6,72,
7,233,16,130,10,110,5,244,254,142,246,207,241,235,252,141,7,60,4,222,252,153,0,161,12,211,10,21,7,118,255,62,255,214,9,232,6,24,6,111,11,51,20,30,27,42,15,127,8,38,
8,227,7,163,6,215,0,210,252,69,5,137,12,81,10,4,5,8,9,133,10,151,9,81,11,120,12,75,10,161,11,166,12,52,6,33,253,155,254,36,4,118,9,33,10,179,12,252,15,13,
16,64,14,76,14,124,7,216,3,59,14,234,10,201,4,109,10,47,14,42,11,41,10,207,14,77,9,101,14,44,15,128,4,215,1,157,8,61,12,65,13,165,12,109,7,68,11,178,9,38,
13,62,17,169,17,146,11,166,10,40,10,104,15,122,11,246,16,248,21,190,12,59,12,83,10,145,11,123,10,137,5,0,11,98,19,128,19,248,10,87,6,114,8,14,9,249,3,88,1,68,
8,97,12,166,8,206,4,123,2,143,11,114,9,202,4,123,12,184,17,159,18,96,1,10,250,159,5,213,1,171,252,174,247,142,5,183,6,226,5,86,9,6,10,81,12,89,8,103,3,130,
2,191,11,31,13,210,6,228,0,207,6,90,15,42,16,13,22,226,8,13,1,253,253,34,251,87,1,235,0,52,0,110,255,141,2,47,0,198,1,144,1,89,254,150,251,237,2,238,7,182,
5,180,0,121,247,39,244,218,247,95,253,133,249,119,253,113,255,232,0,44,2,110,253,148,251,228,251,79,249,206,238,53,237,103,247,177,251,231,251,48,250,156,0,229,255,115,251,181,251,25,
254,119,4,137,252,128,249,96,249,168,251,10,1,147,11,191,4,141,253,179,249,122,254,115,7,40,3,153,250,70,250,152,0,212,1,247,244,237,234,81,247,21,252,6,244,7,239,199,241,213,
249,48,250,76,238,59,233,182,243,213,249,124,253,197,250,67,249,176,251,82,0,65,2,70,251,83,251,52,246,194,241,95,247,21,251,15,253,63,253,194,250,72,245,210,248,197,251,219,247,183,
248,140,254,61,250,59,250,13,255,248,254,2,252,179,4,247,255,245,251,178,254,161,0,25,0,28,255,94,252,250,254,164,6,134,1,236,248,174,247,143,252,57,253,159,1,182,2,174,1,67,
254,247,249,100,249,110,0,222,1,161,253,165,253,65,2,230,0,35,1,145,254,77,251,44,255,44,248,153,244,247,249,185,255,88,253,180,253,86,253,106,255,164,255,69,252,96,251,50,253,49,
252,178,242,250,247,255,252,103,1,59,3,230,255,115,246,222,249,171,253,19,250,150,245,39,243,70,247,165,252,221,254,8,252,176,245,171,246,175,251,30,254,106,253,210,253,95,253,185,0,28,
254,62,252,14,1,148,253,73,250,227,252,176,1,108,4,162,0,16,250,71,250,208,254,162,253,59,249,75,0,247,0,59,253,40,255,80,249,236,249,208,3,146,1,35,255,30,2,87,255,33,
251,3,254,224,253,190,0,87,4,212,5,76,255,103,253,138,255,241,253,68,250,146,249,8,251,45,255,221,254,241,248,252,249,99,249,76,1,192,0,248,253,175,254,43,7,141,5,255,1,169,
255,146,255,144,5,154,5,60,4,108,2,236,2,7,13,9,16,6,7,72,0,180,1,197,1,6,6,214,11,246,6,69,2,78,2,140,3,5,3,118,9,17,3,175,5,51,13,255,3,61,
252,75,255,45,3,22,3,249,11,146,10,82,2,120,2,59,4,201,3,178,253,0,4,167,4,20,5,247,6,85,3,173,251,81,254,102,3,24,6,207,7,195,2,152,254,95,4,187,6,141,
2,84,5,241,8,188,10,83,9,220,6,209,7,24,13,236,16,48,10,141,8,211,10,34,5,20,8,135,13,246,7,26,11,162,10,172,5,26,15,46,12,144,9,174,12,172,19,72,11,191,
7,65,10,251,7,14,7,87,9,155,5,183,3,185,9,145,12,199,7,234,4,202,11,121,12,198,9,165,15,6,12,28,7,155,12,201,11,67,9,61,6,199,3,5,4,99,10,60,15,143,
22,245,21,67,22,43,20,85,12,167,8,216,0,77,6,129,14,97,11,6,13,177,5,145,3,236,3,10,4,121,11,117,14,180,23,206,27,46,22,73,16,148,7,135,7,154,10,27,8,57,
5,216,10,200,21,110,25,224,14,116,5,121,6,149,11,255,5,57,254,54,10,159,11,183,6,134,2,157,1,199,6,192,5,54,2,182,5,74,4,26,5,1,7,53,3,237,1,248,255,169,
254,242,255,107,247,218,254,100,253,137,249,9,250,149,254,56,2,143,253,214,247,40,242,140,240,229,245,68,253,137,249,87,249,142,2,83,253,76,251,56,250,235,247,232,234,8,234,156,252,64,
251,195,246,95,252,35,251,70,231,59,233,190,246,53,239,125,227,119,234,240,254,121,249,174,244,96,241,205,234,222,238,231,244,148,245,170,243,247,253,125,254,59,251,6,244,218,246,112,242,26,
240,168,246,71,244,227,244,96,244,65,252,116,240,25,236,226,240,220,245,82,232,27,225,191,240,93,244,173,243,30,234,70,240,154,239,64,243,11,247,226,245,204,253,109,251,195,250,68,241,248,
243,51,245,170,245,126,231,108,232,138,242,128,243,164,238,213,234,7,237,112,238,199,243,205,242,162,245,138,249,239,252,123,244,30,244,125,249,116,0,57,248,186,243,62,243,37,242,28,243,108,
237,89,241,127,241,165,247,132,247,147,251,118,241,11,236,153,242,133,243,217,236,219,229,27,247,22,246,136,240,250,229,148,244,249,245,94,241,180,242,100,242,78,2,37,1,49,250,13,246,53,
245,189,247,228,234,9,228,190,232,87,243,194,247,228,238,154,227,198,231,122,240,226,243,28,241,180,245,64,6,135,254,243,243,197,237,2,252,170,1,181,244,70,241,41,245,65,250,190,247,169,
248,161,242,120,243,141,247,16,242,14,235,141,243,247,244,146,241,250,238,149,236,61,246,173,246,86,243,166,238,131,236,31,235,150,240,133,244,235,240,18,243,175,245,107,243,195,236,165,243,33,
241,94,239,36,242,237,242,86,241,154,245,93,245,150,248,107,241,117,235,49,245,120,247,20,248,33,249,48,248,167,246,248,244,73,251,7,247,189,245,173,248,151,247,123,255,56,251,142,252,141,
251,48,250,97,247,200,252,152,249,203,251,166,2,64,251,83,251,194,246,161,247,189,243,114,255,61,249,62,253,231,9,219,252,29,250,126,254,156,249,216,243,67,246,6,252,41,0,20,255,96,
255,91,6,247,6,236,250,144,1,146,1,190,247,204,247,113,4,55,255,244,6,171,4,194,244,193,252,79,7,39,3,108,11,152,14,244,250,34,253,15,4,148,4,90,5,132,254,72,249,200,
2,173,5,75,0,49,3,6,13,209,18,17,9,219,2,7,253,10,4,243,4,84,11,127,7,102,3,82,1,143,10,11,8,188,6,190,4,139,11,126,17,53,10,224,9,198,8,210,254,138,
247,99,1,150,14,164,8,149,8,247,11,65,6,129,15,56,11,200,9,45,14,231,2,241,255,79,10,165,12,230,11,255,17,24,11,220,253,109,2,72,10,187,10,52,2,53,14,2,18,122,
16,171,9,190,10,69,23,102,21,166,9,87,10,215,13,37,15,141,7,252,255,162,10,117,2,62,9,62,16,39,12,217,10,110,8,230,255,89,247,191,11,220,16,44,12,88,2,193,0,123,
2,229,18,201,14,208,7,199,14,216,255,115,248,26,2,120,9,15,6,4,9,90,5,134,255,189,5,130,6,22,2,175,8,138,4,232,250,255,4,192,4,1,3,210,4,53,17,29,11,233,
4,183,1,22,14,66,11,176,11,156,3,22,4,219,8,160,14,112,10,44,3,180,3,77,255,162,4,190,17,46,12,164,3,240,4,71,1,115,254,10,252,203,5,157,3,44,5,6,10,117,
10,219,0,185,5,8,0,121,1,75,0,252,248,219,0,189,4,114,0,168,252,125,2,47,9,92,5,17,4,235,2,143,5,107,8,252,4,172,3,43,3,101,15,215,13,228,254,191,2,245,
3,172,18,28,25,165,3,214,254,11,5,209,9,148,19,208,1,33,245,6,2,60,4,107,255,122,247,125,255,250,9,37,4,5,8,215,4,63,4,233,13,72,6,179,1,129,6,58,16,99,
9,37,4,50,3,51,3,122,4,223,255,90,255,255,255,56,1,8,255,54,6,174,2,149,1,13,1,4,252,224,244,176,252,137,9,13,0,33,3,17,1,75,248,170,255,120,255,186,254,109,
0,236,6,158,254,206,250,174,253,179,254,52,5,59,2,97,0,159,253,93,253,3,252,235,251,254,1,197,254,155,251,84,251,241,251,140,4,237,7,24,1,204,250,50,0,135,3,87,5,35,
251,188,249,140,251,69,0,36,1,52,245,177,246,242,249,254,246,138,254,43,253,232,255,115,252,130,246,126,243,79,238,10,243,61,248,214,247,115,250,188,240,199,240,254,247,212,246,91,246,155,
255,11,253,26,238,109,246,168,245,230,246,128,250,214,249,1,246,47,244,54,248,84,253,88,248,143,239,129,239,88,245,84,246,233,238,224,237,200,249,233,246,20,248,72,246,121,241,154,245,49,
250,229,245,167,244,198,248,249,248,79,251,241,249,250,243,107,243,163,1,40,0,146,245,138,246,28,247,66,237,189,244,161,252,43,249,111,246,152,244,172,246,62,247,13,250,126,247,130,251,6,
248,82,238,224,240,20,248,242,249,67,255,210,244,119,235,88,243,92,248,141,253,125,238,95,230,34,242,113,248,100,247,93,253,70,12,34,254,196,247,137,249,156,250,132,2,236,8,11,1,143,
247,19,255,113,255,99,249,90,245,88,252,235,250,141,252,53,249,98,2,98,2,164,251,36,252,166,249,50,246,147,254,55,3,211,253,247,252,60,252,145,249,251,254,222,254,231,252,136,255,130,
250,0,250,140,252,114,0,75,253,244,248,231,249,110,4,94,4,81,0,220,247,36,246,11,255,106,5,202,3,169,8,171,11,194,255,19,1,194,5,42,3,139,5,137,22,9,13,4,4,216,
6,9,8,90,10,21,12,135,13,202,9,106,8,60,9,112,12,144,16,201,11,239,8,191,13,153,12,222,14,3,14,155,11,59,14,115,10,251,4,204,11,187,20,76,12,58,7,104,15,26,
18,148,14,193,14,189,11,235,11,141,21,174,15,201,13,91,13,20,11,25,13,186,13,235,10,17,12,214,12,174,8,196,14,82,15,0,12,12,13,207,15,180,8,8,9,53,18,223,13,141,
14,0,14,145,17,162,17,190,9,215,12,24,19,229,17,31,8,55,11,25,12,129,13,193,20,51,22,83,10,20,10,193,10,123,12,153,18,76,14,102,9,47,10,180,8,120,13,91,19,73,
19,112,10,34,8,79,8,196,1,214,10,108,11,189,4,148,6,227,1,246,6,93,4,87,4,92,4,216,7,66,6,3,3,140,3,30,3,245,3,14,1,187,255,63,251,69,252,153,1,85,
6,113,8,189,250,95,246,133,255,250,1,150,5,233,254,43,252,31,252,89,0,89,255,128,4,151,6,22,254,7,255,229,253,66,253,212,254,249,5,33,0,221,254,139,255,112,253,253,255,33,
251,180,255,97,254,196,1,111,2,152,3,167,3,119,254,202,252,125,248,84,3,153,254,91,0,57,254,235,255,182,6,42,249,231,248,13,255,29,248,226,241,184,245,48,255,77,253,186,255,192,
248,223,250,163,252,100,2,31,254,244,254,182,252,89,254,99,1,108,255,15,253,117,2,243,0,95,245,185,253,238,253,6,255,44,5,196,5,235,253,77,253,29,254,25,243,125,2,163,6,147,
0,208,253,3,2,17,255,73,4,203,6,192,0,16,254,145,248,36,0,37,3,156,3,231,255,127,253,145,254,239,250,74,1,119,3,241,254,189,8,125,4,105,249,73,253,129,0,121,255,15,
0,127,3,39,248,164,254,122,0,95,0,232,2,58,2,53,2,123,1,101,6,169,2,143,0,85,250,129,252,70,4,19,1,147,251,125,248,66,251,161,0,143,4,236,5,96,1,242,3,149,
254,130,4,139,2,183,252,112,255,242,3,79,1,8,1,184,6,122,253,109,252,134,0,173,1,155,252,228,254,229,248,207,251,69,2,95,251,47,252,122,250,159,0,156,2,71,0,86,250,185,
4,26,8,111,4,205,1,76,1,67,2,197,0,82,2,149,0,141,4,80,2,69,254,134,248,46,249,192,1,221,2,203,252,176,251,99,254,218,254,101,3,193,2,35,249,54,245,12,2,5,
2,238,7,234,4,254,4,183,3,190,1,233,0,15,6,251,9,45,252,4,4,130,1,150,3,142,2,24,1,40,3,199,255,46,1,22,248,56,6,123,7,228,0,234,1,175,1,104,255,254,
252,233,2,74,3,94,255,9,251,208,2,119,11,247,4,220,0,195,254,238,252,113,250,187,0,92,0,83,1,11,7,148,249,35,245,159,253,42,255,183,253,33,255,84,248,6,244,22,254,194,
251,255,0,74,255,205,252,195,0,164,254,211,250,46,252,3,10,99,4,101,253,106,255,212,1,15,254,87,254,74,255,131,254,148,255,108,3,51,5,125,4,158,0,61,1,154,7,137,4,148,
4,219,0,49,0,179,0,131,0,113,251,142,0,4,3,172,1,211,6,90,3,64,255,123,1,220,0,90,255,168,5,60,6,254,4,87,3,21,3,8,1,125,255,15,2,119,253,216,1,63,
1,121,255,179,248,173,255,198,2,143,0,25,251,173,1,58,254,26,0,71,2,86,1,4,2,198,0,155,254,92,2,113,2,99,6,89,10,161,5,147,255,13,2,113,6,42,252,239,255,192,
252,182,3,81,3,121,5,69,2,223,8,1,6,92,3,163,252,179,0,155,7,98,8,38,4,215,2,124,1,241,254,114,11,145,8,85,2,120,4,206,4,176,253,98,7,69,8,104,255,93,
1,162,7,191,5,242,7,183,1,83,0,75,4,58,7,241,252,113,0,63,0,76,0,117,10,123,254,175,253,234,0,167,255,186,245,50,3,167,2,201,254,40,254,143,249,137,249,121,237,236,
0,179,253,76,5,108,255,18,13,89,1,220,249,194,253,12,254,212,3,7,242,246,237,82,252,183,249,64,254,95,236,197,238,31,253,101,254,107,245,191,246,29,11,190,251,168,251,155,0,199,
237,152,226,143,228,177,2,229,1,222,11,155,14,162,235,102,233,125,250,161,246,19,243,28,245,253,235,162,246,143,246,215,233,121,255,118,18,21,8,115,249,16,248,60,240,163,0,143,253,83,
252,43,250,239,242,181,223,142,242,151,246,51,249,102,241,213,250,193,2,194,239,8,254,128,248,74,238,252,231,96,239,192,252,159,249,62,245,81,243,36,246,126,239,102,248,66,247,130,251,188,
233,124,236,254,248,46,250,176,250,130,253,227,10,237,0,51,251,9,246,233,249,168,255,138,0,161,249,35,250,213,251,78,2,184,14,93,5,114,253,16,1,77,9,83,13,254,13,92,251,91,
250,46,247,213,235,139,228,21,241,35,249,56,252,123,3,250,254,212,251,106,241,162,250,14,243,61,241,36,239,140,243,49,252,127,249,75,243,169,237,96,242,156,246,126,250,132,250,209,247,92,
245,161,248,110,252,132,253,29,247,70,238,136,240,195,250,250,251,5,255,139,248,144,230,23,242,97,249,141,250,12,244,154,249,97,0,204,251,89,252,248,251,4,250,208,253,223,1,160,254,126,
250,81,253,22,8,50,250,57,249,133,253,116,254,252,248,161,3,186,2,100,1,228,252,52,250,143,249,162,251,0,2,121,0,233,249,119,249,253,250,124,253,188,1,29,254,117,248,142,255,5,
14,56,11,60,2,243,7,51,8,107,2,45,3,30,3,17,5,121,3,162,6,203,7,224,0,182,3,214,5,146,251,231,242,90,6,191,4,39,3,76,5,195,13,202,2,183,1,198,4,185,
3,99,16,11,12,177,10,229,3,33,6,3,10,22,13,151,6,217,3,20,5,147,12,56,17,15,13,138,1,198,255,80,9,127,12,177,3,230,1,4,5,102,6,28,10,111,4,220,11,175,
3,57,3,191,4,83,7,124,6,109,11,216,10,45,6,118,6,28,251,115,1,237,5,110,8,221,2,28,4,7,2,170,5,20,4,71,6,59,7,116,4,3,5,229,2,173,7,245,5,192,
252,32,238,21,244,104,1,197,6,103,1,203,0,79,1,188,7,48,7,218,4,55,9,62,12,191,7,233,2,200,5,117,6,188,17,69,22,207,11,179,3,180,8,80,255,190,2,14,10,178,
6,255,6,15,11,247,1,90,254,27,11,201,13,33,3,152,4,121,9,252,18,157,13,69,6,186,8,76,10,96,13,52,10,174,7,112,8,136,19,209,22,43,15,166,6,230,5,135,254,154,
249,170,246,177,250,73,4,100,7,34,7,201,3,30,1,109,11,41,7,44,6,211,13,124,7,124,0,157,4,125,7,86,7,205,0,109,5,31,3,163,6,251,9,71,14,132,8,45,8,245,
4,229,7,77,7,17,3,141,8,146,6,87,6,195,8,233,6,192,252,81,247,39,7,88,2,238,255,216,1,195,6,133,255,246,3,101,0,32,255,242,11,23,10,86,6,136,2,9,0,52,
250,149,8,28,2,170,1,169,6,227,255,49,254,192,0,2,2,32,0,66,3,248,248,75,247,102,253,100,254,95,249,93,250,247,244,4,251,245,252,28,250,69,249,30,7,12,8,90,2,245,
250,44,253,34,3,63,5,4,250,203,248,25,249,65,246,4,1,177,249,189,246,249,248,96,247,175,238,163,249,121,246,160,248,29,247,236,246,178,253,200,255,20,248,4,247,67,249,197,251,123,
243,220,254,107,246,205,248,109,1,69,1,1,255,162,246,180,245,204,252,214,0,80,247,147,237,212,240,112,251,167,247,134,239,9,234,231,236,226,243,224,245,124,247,81,241,187,235,66,244,222,
241,233,239,31,246,98,248,153,241,21,243,108,241,8,249,176,241,15,237,139,240,27,241,82,239,79,231,153,234,204,239,157,242,101,242,174,234,153,234,126,240,116,243,165,236,88,228,183,230,66,
238,217,243,93,242,175,233,107,236,243,254,35,253,43,245,27,244,29,242,136,234,254,238,50,245,90,243,249,241,203,243,211,228,119,238,102,245,4,243,252,246,7,243,89,241,214,246,137,243,145,
235,181,248,157,252,236,248,216,245,59,241,198,238,16,246,147,1,213,251,218,244,29,244,110,250,45,4,107,254,65,243,5,250,68,2,98,7,95,250,12,247,150,246,198,248,169,253,254,240,203,
244,155,246,178,249,18,250,247,3,70,251,215,245,170,247,131,248,243,252,213,246,163,248,191,246,170,251,40,250,165,253,132,249,40,239,235,247,177,248,184,244,46,252,124,248,102,244,33,252,137,
253,216,248,203,238,131,240,4,249,19,247,81,237,223,242,89,241,179,249,161,248,15,247,86,245,22,244,255,250,129,250,151,253,51,255,113,6,225,4,213,255,154,250,14,1,241,250,107,245,17,
253,9,253,51,253,84,254,192,1,6,2,48,255,250,250,247,248,125,255,106,254,20,4,182,255,51,248,119,249,76,253,206,11,233,5,14,253,2,5,21,22,84,18,1,6,178,2,188,5,129,
8,108,12,58,11,201,4,70,4,98,4,206,2,205,255,15,3,161,5,237,2,224,251,98,9,189,6,138,5,11,9,138,16,124,11,74,8,81,18,1,9,239,10,229,11,96,16,246,7,123,
9,9,13,114,20,65,19,187,13,137,4,191,11,199,24,60,18,136,4,125,0,95,11,141,12,60,8,139,10,190,12,162,9,42,14,67,12,68,10,117,5,161,15,51,17,120,14,205,20,45,
23,207,12,242,13,115,14,153,11,146,12,52,8,116,11,185,13,250,14,70,14,21,15,122,10,105,10,77,14,22,16,116,8,4,13,162,17,50,18,202,6,171,252,149,5,210,15,100,20,163,
13,198,12,124,20,196,21,83,20,224,14,50,13,201,15,159,17,210,12,140,13,143,11,41,15,131,14,18,0,214,3,51,12,28,12,25,15,110,21,79,15,185,12,179,10,24,7,103,11,61,
25,210,14,147,10,195,9,39,18,119,28,106,25,50,14,170,9,4,11,99,19,158,17,209,10,162,5,64,15,0,14,44,10,11,3,247,8,217,8,75,6,103,13,30,8,104,16,126,10,130,
5,50,2,184,7,5,12,199,6,130,8,232,9,101,3,241,7,100,5,247,4,194,10,216,8,155,2,192,4,23,5,210,8,108,10,107,5,244,255,220,2,224,7,206,7,74,7,85,9,175,
2,62,2,78,9,89,2,91,240,174,6,168,14,4,10,78,7,59,10,204,2,30,8,168,10,60,8,170,11,116,12,117,21,39,12,34,8,159,6,173,14,161,21,71,5,161,5,233,6,244,
1,59,255,119,8,154,2,168,4,15,4,240,252,162,254,186,3,73,10,161,5,184,2,140,12,136,22,206,20,169,7,86,5,156,7,98,14,2,12,117,2,254,3,7,13,31,6,126,0,182,
255,68,4,141,4,200,1,96,2,18,255,127,0,103,1,87,3,45,5,246,2,12,5,32,1,133,1,231,9,195,11,76,3,143,254,124,254,223,255,115,7,208,253,105,248,254,247,48,0,241,
3,105,245,81,239,123,243,146,251,69,253,78,243,94,240,100,233,129,250,127,246,182,242,143,242,214,250,113,251,251,247,2,243,92,237,54,249,75,250,147,248,99,247,91,250,39,247,35,252,248,
247,219,245,118,247,2,238,219,235,140,245,221,244,131,241,110,237,227,242,126,237,142,247,199,244,6,239,60,238,186,244,9,255,132,249,196,241,65,240,93,248,147,253,113,254,50,244,30,250,9,
0,255,252,90,240,94,244,37,243,44,241,85,246,119,238,211,244,217,244,36,238,34,241,51,253,199,244,4,244,232,244,179,239,189,246,253,249,50,253,3,246,88,251,66,253,141,250,65,0,247,
246,110,247,77,0,129,253,54,249,222,242,185,246,163,3,83,6,244,240,40,235,245,242,202,252,182,249,137,243,204,244,58,244,10,248,59,244,134,246,130,244,227,241,9,248,133,249,222,246,164,
250,233,1,255,249,28,249,55,248,165,253,1,248,112,240,231,246,249,250,219,251,96,236,248,242,58,248,1,249,13,249,132,241,149,234,150,246,199,250,26,245,110,237,96,231,36,244,223,250,71,
250,102,246,88,244,97,254,87,254,21,252,214,249,35,251,169,2,0,252,62,251,30,251,115,255,205,0,93,252,26,245,25,248,95,252,183,249,185,0,235,253,123,254,226,252,236,253,242,254,145,
253,109,1,57,255,111,254,185,252,200,6,48,6,223,3,62,255,166,0,21,15,35,21,4,9,15,255,211,4,48,10,172,4,43,251,149,1,252,1,229,3,166,6,17,1,217,1,114,1,47,
2,45,255,185,255,57,0,214,7,189,2,44,6,79,4,37,1,117,0,100,2,104,2,177,4,117,23,220,3,120,255,39,4,41,9,73,6,41,5,250,254,253,0,166,7,249,10,180,251,102,
245,102,252,129,5,57,255,197,245,32,247,206,4,83,7,156,5,118,7,104,1,127,8,19,9,186,6,153,3,120,11,231,13,186,10,255,5,20,9,108,7,38,0,148,10,104,9,47,8,223,
6,145,6,245,7,56,3,113,8,176,5,46,4,139,0,156,5,135,9,98,8,117,6,150,11,176,19,182,23,178,13,13,7,72,14,209,22,72,19,191,14,65,8,196,11,210,17,36,12,57,
5,17,8,236,8,158,7,126,10,185,0,125,2,226,8,232,1,117,4,188,18,203,13,212,8,91,10,249,6,160,7,209,12,94,12,115,8,202,17,152,8,91,8,152,6,7,6,90,12,173,
19,242,13,35,5,53,3,97,8,40,13,114,11,140,2,218,250,253,2,60,9,15,4,136,7,87,7,209,8,172,6,24,5,216,11,109,12,201,8,48,8,237,5,181,11,46,9,231,0,109,
2,142,5,210,7,184,9,167,249,231,1,43,4,253,4,16,0,139,251,243,0,16,2,147,5,122,1,79,252,36,255,8,6,35,5,31,3,205,1,217,251,24,2,111,8,26,4,200,5,194,
16,94,9,79,4,181,0,202,2,182,5,183,4,83,5,72,0,210,1,78,6,176,3,249,0,144,4,32,255,210,4,227,255,20,0,223,8,182,5,93,1,32,4,63,253,90,255,217,3,137,
3,215,251,8,249,255,254,120,3,161,5,224,255,254,0,180,254,13,252,207,2,31,0,218,2,193,20,217,24,7,10,100,249,111,254,253,7,92,22,176,16,253,251,247,254,33,254,34,254,55,
6,21,18,130,6,4,254,242,3,214,16,138,18,149,2,128,251,36,255,181,5,39,252,240,239,6,248,8,253,74,248,118,246,20,239,82,251,151,252,239,249,194,243,18,237,131,241,15,251,59,
251,228,241,83,225,231,241,196,252,249,251,10,250,7,254,33,247,187,244,159,251,77,251,91,255,38,6,14,4,43,252,72,251,200,249,19,255,190,6,26,251,148,252,219,249,169,241,46,248,22,
253,126,6,81,253,193,247,244,240,209,1,212,17,118,5,93,250,13,248,198,255,111,254,188,254,211,251,253,249,239,255,39,7,87,249,166,239,216,248,197,254,176,247,58,255,240,255,127,250,170,
250,145,247,95,251,217,246,29,253,133,248,104,255,123,252,70,249,62,252,147,251,114,247,7,251,243,4,51,241,93,239,59,248,32,252,147,8,190,1,37,247,241,241,28,252,36,0,208,251,136,
244,151,242,160,247,73,244,177,232,177,234,141,236,167,248,98,246,49,246,230,244,205,243,98,251,107,248,214,247,3,240,194,245,235,240,224,247,20,249,228,250,62,234,94,242,176,249,168,247,107,
245,2,230,234,236,189,239,180,247,253,241,126,239,39,237,53,239,237,244,249,247,165,241,9,244,41,247,4,248,201,249,118,243,118,245,60,252,199,10,22,254,149,247,139,248,88,251,12,253,211,
250,145,249,36,249,21,244,65,246,95,251,110,249,237,247,85,243,215,234,207,227,96,246,161,250,134,246,49,246,119,252,59,253,93,252,185,249,174,249,123,3,150,0,211,250,230,250,34,253,106,
2,181,255,201,247,97,246,137,251,210,7,61,7,126,248,137,239,173,249,231,253,224,246,89,248,127,248,86,250,234,253,96,255,37,5,139,0,236,255,61,254,144,254,96,246,96,251,114,4,241,
251,187,255,174,248,158,243,252,246,163,0,247,1,221,3,216,1,175,0,102,1,186,253,251,0,30,255,161,248,78,243,154,250,210,0,30,252,78,241,188,239,209,255,42,10,188,1,184,247,7,
1,181,7,11,2,15,1,22,1,31,0,175,0,67,254,62,6,39,2,69,5,66,11,147,6,101,253,81,2,175,254,216,2,139,1,51,0,132,0,181,1,251,5,62,2,179,10,6,7,110,
3,9,255,170,254,66,8,244,14,166,3,85,1,34,5,174,11,5,15,143,8,0,255,149,6,93,7,238,6,48,255,84,255,165,0,2,253,63,246,45,5,157,6,82,1,115,3,38,255,8,
245,169,247,40,5,133,0,66,3,176,1,225,250,24,250,254,0,55,255,197,2,8,9,170,5,125,249,1,0,83,3,25,3,71,0,178,248,36,252,57,0,186,252,66,246,24,242,7,246,209,
255,94,252,13,235,184,236,145,248,103,0,179,255,254,254,127,5,143,4,16,2,172,255,126,2,154,9,98,10,190,2,78,254,25,1,72,251,193,246,162,255,137,254,237,255,246,249,253,246,163,
243,82,254,133,2,66,251,46,252,250,250,73,6,18,8,1,0,19,253,124,7,110,8,36,4,126,2,24,254,194,251,100,6,113,19,58,5,149,0,115,4,133,0,197,245,107,255,104,2,2,
3,172,9,246,4,57,255,39,254,19,2,189,255,49,9,174,5,3,248,238,1,123,1,12,6,208,13,169,6,143,0,230,2,248,0,51,0,83,13,208,3,68,1,71,9,15,9,98,5,141,
254,75,255,216,3,24,10,80,0,181,247,74,250,12,1,141,4,184,251,182,249,27,2,111,8,121,5,194,8,197,7,172,1,248,4,176,6,163,3,89,10,133,5,185,253,168,3,179,5,252,
8,226,9,49,253,15,254,215,3,170,5,221,0,33,6,133,0,143,0,36,6,106,252,119,248,91,0,61,8,117,8,25,2,0,248,145,0,163,5,148,9,42,5,58,254,178,7,247,6,250,
7,196,5,121,3,105,1,29,2,122,8,217,4,206,3,201,4,30,4,221,252,102,3,220,4,173,3,60,1,97,248,89,7,127,9,68,3,107,4,250,5,20,14,133,3,35,6,224,2,199,
14,199,19,3,13,117,2,34,2,12,12,243,12,245,12,33,6,55,1,17,6,200,15,66,254,252,245,236,252,150,2,161,252,76,1,100,10,85,8,158,2,141,0,38,1,183,6,216,15,149,
2,64,2,63,3,202,0,85,6,113,3,3,0,234,5,139,11,224,250,233,248,209,0,247,2,174,5,145,254,24,247,211,248,243,255,84,1,70,0,22,242,182,240,26,249,72,2,52,251,109,
244,115,245,189,1,56,2,127,2,215,1,251,253,226,254,59,254,6,2,42,255,20,0,224,251,126,0,126,1,40,4,204,1,86,253,202,3,231,253,169,1,92,253,38,1,14,249,131,251,115,
3,197,0,227,253,31,0,87,5,17,3,65,1,155,253,115,3,86,0,68,10,75,5,51,254,254,3,119,16,230,7,94,255,180,0,62,2,190,3,10,252,39,1,152,255,74,1,223,249,204,
4,138,251,186,254,199,0,47,253,226,242,180,249,113,8,113,2,208,2,49,4,24,2,150,253,41,2,82,1,192,3,174,2,121,0,98,255,150,255,91,4,115,8,48,11,150,5,165,255,139,
1,214,11,20,12,231,250,86,243,152,255,148,0,241,249,177,252,146,1,145,1,123,1,47,4,54,8,111,3,170,2,163,2,80,1,140,255,164,10,38,8,50,254,129,1,176,255,120,254,166,
252,66,6,166,0,50,2,92,253,92,247,80,248,37,252,117,255,10,254,115,249,236,245,100,252,40,254,193,252,26,241,139,238,220,252,135,2,163,254,212,250,176,247,78,3,56,1,85,252,246,
253,159,248,226,249,211,242,168,0,118,252,71,5,141,0,160,250,176,244,66,251,173,248,203,251,1,7,14,252,44,250,113,251,202,252,184,249,142,2,123,254,31,249,230,249,20,249,174,253,77,
255,142,255,233,249,137,249,62,4,64,15,243,5,107,249,201,254,127,3,142,0,47,253,212,248,21,249,122,249,129,245,61,244,19,246,243,249,207,250,119,253,79,242,34,243,140,247,164,248,62,
245,4,1,10,248,33,243,53,249,15,247,231,251,29,252,218,253,184,245,152,248,131,251,150,249,93,245,23,243,18,245,61,251,57,251,146,245,5,239,109,240,203,249,221,249,7,246,141,239,47,
244,19,248,170,249,200,251,148,248,209,255,140,249,126,250,232,251,232,254,8,6,16,0,98,250,118,254,62,0,245,245,75,247,214,254,26,252,179,251,32,249,192,244,2,253,33,254,127,249,39,
241,19,248,207,251,181,6,6,254,79,249,217,252,244,254,155,5,224,0,125,251,105,251,96,251,119,3,255,2,251,254,129,254,237,4,167,252,167,248,202,252,140,251,25,254,180,2,208,7,224,
253,32,0,184,3,255,255,231,1,246,8,147,255,128,4,227,2,7,0,108,4,231,2,187,0,246,6,64,4,235,252,6,2,190,2,83,4,46,12,95,13,95,252,212,253,47,1,12,5,234,
16,6,4,253,249,175,253,138,3,73,10,206,6,151,0,151,254,111,2,227,1,144,5,184,8,68,254,143,0,108,2,58,0,254,251,253,6,109,4,254,2,38,4,17,2,151,7,71,3,237,
2,163,4,2,8,51,4,173,250,106,2,37,3,16,5,150,249,164,250,213,253,209,4,24,0,219,249,251,243,24,251,229,0,215,3,129,0,216,250,36,245,212,1,34,4,234,2,127,255,25,
254,165,249,220,0,240,3,79,255,53,7,229,3,149,3,7,1,22,6,207,254,4,253,145,2,201,0,125,4,193,3,46,2,239,252,246,1,31,4,248,4,118,5,22,3,26,19,96,11,36,
4,43,4,217,16,162,18,120,11,38,8,76,4,225,6,167,15,202,12,211,10,255,5,176,5,221,7,51,252,0,5,28,9,152,1,199,3,46,13,243,8,0,8,75,7,221,1,113,10,224,
14,198,10,45,8,177,6,165,6,71,7,213,12,68,11,115,8,127,11,171,7,118,7,253,8,16,6,160,11,146,15,183,7,199,5,11,7,145,9,146,15,145,23,141,15,148,3,252,4,48,
13,176,14,50,6,128,9,82,10,219,9,99,15,151,19,0,18,231,4,20,7,70,12,101,11,242,2,73,6,100,9,232,8,165,5,231,8,12,17,7,7,101,8,94,7,182,13,156,7,155,
2,91,7,12,8,25,2,171,2,113,1,236,0,187,6,231,4,150,4,210,251,146,253,51,1,232,5,15,2,155,0,247,1,94,1,19,6,149,4,40,4,37,250,99,5,113,4,255,4,15,
3,248,9,68,6,27,5,73,2,24,7,104,6,162,250,233,7,180,3,200,2,13,1,207,11,8,2,147,255,203,4,176,2,159,11,41,10,249,8,164,6,13,2,192,254,227,255,243,1,254,
5,117,4,179,253,198,4,17,14,224,12,100,1,187,0,63,2,105,252,93,252,161,5,251,0,47,254,168,255,151,0,35,251,113,254,169,254,230,252,114,251,131,249,229,254,17,253,240,253,60,
252,226,253,86,250,176,253,231,253,218,254,14,0,59,254,214,252,215,251,38,254,241,255,140,251,220,254,26,254,145,252,237,3,106,6,73,251,125,243,47,248,116,253,7,4,173,247,27,252,83,
252,7,251,226,254,66,254,222,0,128,242,152,250,221,247,92,252,139,250,42,251,126,248,90,249,95,246,93,239,202,0,95,253,211,250,150,247,137,252,46,245,7,246,170,251,27,248,97,247,135,
245,172,252,43,244,189,245,169,247,240,239,17,229,192,233,169,248,58,247,9,243,249,242,203,236,45,245,23,249,169,247,35,245,245,247,198,253,240,247,64,247,188,247,53,2,29,251,63,244,149,
244,83,248,84,240,119,243,57,252,248,248,40,247,252,243,107,252,10,246,52,248,94,250,22,245,144,0,14,5,20,8,36,249,59,247,45,248,39,250,233,250,75,1,205,251,242,244,116,249,96,
253,19,0,240,254,70,248,176,249,19,251,47,243,162,248,212,248,163,247,96,244,0,239,197,237,106,248,81,248,123,243,244,249,11,247,213,248,214,246,203,248,192,243,82,247,73,245,138,244,253,
248,205,254,94,0,68,244,105,244,143,244,166,250,251,248,165,240,105,246,199,242,255,249,4,254,217,250,149,252,218,249,60,249,193,253,7,4,171,251,130,255,162,253,178,250,60,5,1,5,183,
253,217,240,157,251,36,251,77,249,235,252,71,252,165,248,44,251,66,241,195,245,188,7,218,255,154,253,70,252,243,252,159,2,158,7,128,1,196,251,216,249,100,246,203,246,88,254,194,253,123,
252,205,248,190,246,224,245,230,255,6,253,57,249,133,244,186,241,123,250,194,254,94,251,66,251,189,251,130,248,2,252,230,252,118,250,176,251,156,3,5,2,155,254,255,252,204,250,233,1,138,
3,182,252,60,254,172,0,160,2,88,251,122,252,79,254,171,254,184,254,85,255,156,1,167,0,130,255,180,3,233,15,247,11,154,4,20,0,74,255,65,1,113,6,215,8,214,7,142,0,11,
2,88,3,178,3,55,6,137,3,156,0,5,3,91,11,14,3,191,1,6,2,240,255,40,255,1,5,13,7,162,2,20,2,188,253,130,2,19,3,82,8,40,3,69,2,167,0,45,3,168,
7,226,2,64,6,147,10,100,255,187,252,63,254,166,4,9,8,1,11,85,6,176,255,218,3,91,8,247,8,84,8,224,7,234,6,167,5,51,10,57,19,232,11,182,253,57,5,70,9,86,
13,243,12,169,11,181,2,217,6,83,5,159,4,255,6,62,6,27,9,118,7,105,7,126,2,38,10,18,10,186,7,111,4,129,251,38,3,161,13,192,10,22,6,190,4,49,9,121,253,31,
1,158,8,39,7,26,253,185,250,2,0,104,9,55,8,25,4,38,1,119,251,133,0,56,8,12,3,108,251,90,2,27,10,190,10,152,9,90,7,173,5,23,13,54,9,184,7,169,7,227,
14,53,11,186,2,49,7,185,6,242,5,44,5,137,11,243,7,30,7,31,2,48,8,152,14,119,9,106,8,43,4,235,250,214,5,116,13,190,14,149,6,67,4,71,8,49,10,4,13,82,
9,213,5,211,5,251,255,252,6,33,6,141,5,56,8,42,9,12,246,50,251,230,5,157,5,196,6,136,6,165,6,148,1,220,4,8,1,142,5,94,6,223,255,237,1,80,6,214,5,206,
4,139,5,190,5,102,3,137,1,5,11,116,14,7,8,80,0,160,7,162,12,176,6,141,2,20,0,22,2,203,1,180,9,157,8,101,7,216,0,64,2,202,254,88,0,82,255,15,3,95,
0,80,253,117,254,246,251,148,8,132,1,232,0,189,253,20,2,12,4,15,0,173,255,1,1,90,1,189,250,243,253,140,255,29,255,7,0,57,0,58,250,230,246,204,254,235,253,183,250,101,
248,179,245,76,251,59,253,22,250,204,251,32,250,115,248,27,253,228,255,97,245,202,251,192,1,234,252,227,252,188,254,225,2,161,245,83,254,57,252,138,255,112,5,243,7,149,5,29,249,253,
251,135,248,233,3,127,252,30,250,147,250,196,254,82,252,133,242,67,245,42,249,83,247,70,241,181,243,6,0,113,3,57,249,51,244,238,241,166,255,129,254,193,250,218,246,131,251,177,248,139,
244,1,255,210,248,163,254,179,245,224,244,242,235,64,245,255,246,236,248,128,254,105,241,24,247,101,248,44,249,125,238,55,249,214,255,191,249,53,249,49,253,29,2,102,245,206,244,13,248,126,
253,217,254,206,7,214,3,10,250,54,248,188,249,50,2,115,4,87,250,251,247,102,250,125,250,246,251,247,249,174,248,1,248,173,247,151,242,248,251,165,253,207,247,112,241,223,240,70,243,89,
241,209,249,88,246,73,252,240,248,39,251,209,250,64,249,203,252,42,246,202,248,112,244,97,249,235,246,95,241,136,239,217,238,11,246,188,249,204,251,103,253,190,253,98,250,92,247,46,254,218,
255,93,251,206,0,238,248,215,250,218,0,142,1,225,239,76,248,27,251,248,251,107,250,156,254,93,255,41,251,68,252,52,244,64,6,48,5,131,0,234,253,218,253,154,252,123,6,176,14,40,
255,221,253,149,251,157,250,108,251,106,254,194,253,11,255,228,251,94,245,166,255,171,4,163,254,57,251,131,241,90,245,200,1,79,3,108,253,55,255,90,251,104,248,101,255,209,255,20,2,171,
2,74,9,179,3,61,255,35,255,117,254,179,5,168,2,226,250,168,0,218,5,25,255,106,248,135,252,159,255,60,1,59,254,42,3,96,4,58,1,46,0,111,7,245,15,149,4,120,2,234,
1,153,2,140,4,218,10,97,9,131,6,197,1,31,7,155,6,241,10,166,6,24,4,113,1,99,5,107,15,153,2,186,2,188,2,229,254,208,250,21,3,220,5,167,2,44,2,54,255,45,
4,66,4,165,8,125,3,109,2,215,254,50,2,180,10,197,1,104,6,103,12,235,255,146,252,249,255,98,4,153,6,235,9,142,0,234,253,78,2,57,7,196,9,136,10,195,8,118,3,203,
4,103,8,43,19,168,15,78,254,144,4,246,5,160,8,69,5,135,12,212,2,187,5,214,5,122,4,195,10,60,9,92,9,86,4,178,8,48,3,244,7,143,8,38,6,50,6,89,2,168,
7,160,16,16,11,187,3,56,6,189,7,232,1,91,3,142,6,154,2,195,254,240,248,234,251,45,6,34,5,165,4,172,2,141,3,218,1,0,7,213,4,94,251,95,0,72,6,220,8,141,
7,205,7,121,255,63,9,49,11,190,6,42,9,124,12,207,10,6,5,80,3,60,7,102,7,43,10,179,10,132,11,112,6,111,4,181,6,42,9,85,10,111,6,150,4,36,1,193,253,178,
9,24,12,244,5,201,2,223,7,205,12,236,11,230,9,71,3,217,7,131,7,100,6,221,5,1,5,37,7,144,10,6,5,70,252,11,3,151,2,94,4,255,1,150,5,195,1,116,4,61,
6,233,252,1,1,235,2,182,2,57,6,6,8,158,3,169,3,67,6,205,3,47,0,43,2,170,12,239,11,100,5,144,6,205,15,141,15,202,9,38,1,72,3,198,2,48,5,21,11,123,
6,253,4,189,2,21,3,35,252,38,6,91,3,57,2,157,254,60,254,61,4,82,254,151,6,96,1,134,4,193,252,132,2,120,4,64,2,242,1,254,3,223,3,142,254,45,3,37,1,179,
2,204,2,4,0,86,254,119,2,98,5,60,0,70,251,69,252,206,254,211,5,78,2,138,254,139,3,248,1,160,2,42,5,13,7,193,252,32,253,206,3,162,3,119,4,114,5,97,9,25,
255,176,2,145,248,135,4,154,12,60,9,107,5,153,4,69,7,48,255,25,10,254,7,124,2,113,2,161,8,241,6,47,250,9,0,251,1,73,251,147,242,142,246,141,1,46,1,180,250,49,
252,7,248,70,3,129,2,156,1,179,253,88,4,153,3,64,251,98,0,128,0,173,9,6,254,220,4,255,253,8,1,81,248,180,253,125,3,192,250,223,253,110,1,183,4,172,248,58,251,218,
254,213,251,42,249,67,253,48,4,78,250,154,252,71,255,150,251,154,0,197,2,250,255,49,250,26,253,119,255,186,1,183,2,98,251,157,253,235,254,48,252,46,249,187,251,16,249,184,247,65,
252,120,250,137,251,248,250,136,248,100,243,14,244,161,251,246,249,126,249,119,237,123,248,119,253,171,251,100,250,102,249,242,255,162,246,130,250,189,249,73,252,119,248,44,253,137,243,131,249,138,
250,228,251,2,252,122,248,96,252,61,251,236,251,8,4,235,5,95,249,143,251,192,250,46,255,168,9,62,11,192,252,254,247,137,251,143,252,34,251,176,250,196,254,234,250,145,254,214,236,141,
245,116,4,53,253,50,251,196,3,19,0,176,249,128,1,112,252,232,254,189,254,52,249,208,251,241,251,186,250,189,249,207,255,193,245,194,243,40,252,244,248,201,245,250,243,109,242,163,250,2,
250,209,238,233,238,195,249,151,248,70,252,84,248,216,237,166,254,242,252,160,255,85,252,212,2,97,250,77,251,26,255,144,252,202,255,21,2,241,6,85,248,117,250,96,254,117,255,186,252,133,
253,211,255,55,252,11,251,184,251,119,5,187,6,167,253,145,251,172,251,220,252,64,255,103,2,246,252,30,245,151,254,219,3,115,253,234,253,74,252,142,249,61,254,174,252,97,2,202,252,41,
252,255,253,205,246,133,248,39,254,155,251,132,253,147,252,31,250,3,253,83,253,175,250,0,247,206,253,180,252,234,252,149,251,80,2,104,3,26,7,84,251,167,253,234,255,224,3,93,2,60,
2,182,254,242,254,101,1,176,255,195,4,94,0,88,254,82,255,152,0,59,1,112,7,230,1,249,0,147,2,92,252,213,2,92,0,211,255,33,0,6,15,110,1,51,250,123,0,12,255,16,
248,130,249,224,5,228,254,88,255,46,251,135,254,176,0,254,250,155,254,170,253,23,247,19,247,18,1,226,0,30,0,115,3,24,0,83,249,119,253,121,252,245,2,127,6,113,249,192,252,19,
252,196,255,192,6,28,6,113,0,28,248,230,252,171,0,61,253,102,1,104,6,21,252,100,0,23,251,36,0,235,5,16,4,22,2,91,255,208,5,158,2,130,0,232,1,236,255,57,253,12,
5,42,0,181,255,119,1,113,255,93,0,157,251,109,248,103,249,142,255,20,251,40,239,70,247,42,0,14,1,206,253,64,246,133,246,83,1,163,0,125,255,111,254,181,255,80,2,49,1,47,
0,159,2,147,6,222,253,14,254,112,255,13,255,65,255,22,8,125,6,215,252,239,253,24,0,208,0,139,254,102,1,41,254,244,255,121,255,3,252,113,250,243,253,225,2,215,253,108,247,116,
2,93,9,250,7,25,0,78,0,80,13,233,2,5,0,175,1,104,254,20,252,152,0,213,5,187,254,146,0,114,251,142,250,69,249,87,255,69,2,149,2,252,253,227,248,32,6,130,1,217,
1,136,254,20,4,23,2,212,254,52,2,14,3,250,2,137,253,146,255,179,1,9,2,248,0,96,11,90,11,236,4,220,255,220,4,36,13,7,13,14,11,34,253,62,3,158,6,16,1,246,
9,63,6,142,4,9,6,54,4,135,2,174,9,9,4,168,3,207,1,221,7,196,250,48,255,93,6,207,1,237,250,57,0,238,13,97,5,57,4,92,254,133,4,200,2,30,8,19,7,79,
3,223,8,167,7,104,3,38,0,155,3,112,5,137,253,219,244,65,0,86,3,165,4,135,254,159,3,65,7,221,1,90,3,142,7,194,11,54,252,99,4,225,3,76,3,189,253,190,15,30,
6,136,0,239,2,69,1,53,10,3,7,200,11,237,4,99,4,6,4,170,0,207,255,198,254,253,1,103,254,166,5,46,0,248,5,180,2,192,255,214,247,119,246,163,253,109,4,55,1,207,
249,21,240,196,250,249,8,178,2,170,254,40,0,47,253,208,252,150,255,140,0,178,1,49,252,63,248,15,252,15,253,241,255,63,253,204,5,111,250,234,248,201,255,251,254,228,249,7,251,215,
1,254,0,216,0,45,253,249,3,214,1,74,253,36,255,113,4,17,1,255,6,223,1,48,255,169,255,38,254,152,251,5,4,97,7,61,255,176,253,229,250,181,4,180,3,75,3,189,250,135,
1,112,10,166,253,208,255,55,255,199,253,203,247,66,5,105,253,67,249,42,255,222,242,237,247,34,249,164,2,11,255,117,254,112,244,126,245,85,5,65,0,34,255,69,255,126,255,19,250,248,
254,30,255,42,5,79,12,172,255,152,245,117,252,172,1,6,8,37,4,171,249,200,247,27,255,219,254,247,2,146,2,52,248,126,251,162,254,248,254,66,246,65,1,193,4,254,254,154,0,31,
251,158,250,246,1,177,0,46,252,165,3,196,3,254,1,72,0,253,254,32,252,218,250,183,253,204,254,142,254,222,251,128,246,212,254,119,254,107,254,82,254,133,251,1,243,16,243,54,244,58,
255,251,251,69,252,228,243,249,253,103,252,68,254,37,254,217,244,188,254,19,254,121,254,94,255,70,4,225,250,10,248,37,254,221,253,149,255,222,254,234,255,129,248,0,252,132,253,148,254,215,
255,77,246,163,0,188,253,39,250,185,2,196,3,241,255,227,255,231,252,67,249,67,0,119,4,171,1,148,253,166,249,64,252,218,254,177,255,143,254,175,252,245,244,172,241,224,2,38,255,89,
253,140,249,151,250,136,246,179,254,110,2,181,253,131,3,42,250,152,249,184,247,159,253,82,250,94,252,246,249,99,247,15,253,20,253,45,1,194,255,208,245,113,248,3,254,148,252,57,254,96,
0,40,3,85,254,200,255,192,255,170,10,205,10,182,2,62,254,233,255,68,4,221,3,185,9,184,1,103,254,39,8,12,13,202,2,162,254,97,255,189,253,220,7,1,255,80,247,172,255,133,
253,110,251,62,247,214,255,232,4,227,255,211,254,64,253,96,1,97,255,147,1,38,1,173,6,199,253,217,255,46,0,94,0,230,3,24,9,110,0,26,250,18,251,111,2,210,255,121,251,55,
250,50,251,217,0,190,254,237,254,119,0,184,1,155,1,116,255,210,254,130,252,0,13,117,6,207,0,111,1,112,255,0,5,129,0,107,3,112,255,216,3,158,7,27,3,49,3,84,1,82,
253,7,0,221,6,55,0,3,0,224,1,57,2,240,247,91,250,169,250,147,1,57,252,132,242,94,244,190,255,249,5,253,255,186,0,248,253,45,252,218,253,86,1,64,254,84,4,15,4,62,
249,130,255,94,4,38,4,35,255,67,6,29,0,210,1,115,0,10,2,98,3,223,252,23,2,92,2,64,6,3,2,142,3,98,1,172,1,6,3,163,3,204,0,119,2,131,4,225,254,94,
255,136,8,194,8,106,8,50,2,4,253,22,12,215,7,67,6,24,2,137,0,165,0,70,254,205,8,140,3,101,2,63,0,167,3,17,252,224,254,34,4,95,4,68,8,123,252,155,251,163,
252,203,2,224,254,127,254,32,5,3,251,142,2,208,3,211,0,35,249,199,255,55,7,2,3,238,3,38,10,149,12,173,6,149,2,16,8,74,10,182,5,133,8,47,1,193,3,35,1,206,
6,206,0,54,6,209,6,116,4,184,2,255,253,186,5,167,255,180,3,108,254,200,8,8,255,117,0,106,5,32,2,230,250,220,250,107,8,216,7,101,3,169,2,108,7,88,3,32,252,182,
3,176,3,168,253,189,254,76,253,220,252,180,2,41,6,175,254,20,253,147,248,89,253,109,5,95,253,169,247,153,252,126,1,140,2,180,4,181,5,225,0,179,3,30,2,139,4,203,5,16,
11,61,5,32,0,8,2,29,4,231,15,153,251,148,252,31,0,131,4,48,2,68,252,3,7,166,1,240,1,130,253,206,3,134,1,219,8,50,3,15,0,26,254,101,1,102,4,58,1,174,
1,201,0,209,247,2,245,118,0,167,0,26,1,190,254,115,245,193,245,248,0,130,1,73,1,165,2,188,5,139,4,81,0,139,0,49,0,254,17,26,7,196,248,77,1,205,5,168,252,172,
249,236,1,15,254,190,4,151,252,160,252,133,2,152,1,58,1,97,3,80,6,74,3,216,8,125,4,186,0,40,8,96,9,34,5,50,6,229,0,180,2,214,10,45,10,109,255,131,1,60,
255,111,2,58,16,128,252,5,0,142,0,87,2,189,248,26,6,221,3,110,255,184,1,33,252,105,247,180,246,159,1,166,255,130,253,90,252,17,254,39,254,116,253,105,0,237,0,193,0,139,
250,96,247,7,255,130,255,253,255,60,253,12,252,90,252,130,2,241,7,53,2,207,247,0,254,179,254,172,248,74,253,179,251,208,0,50,0,124,250,127,239,67,250,84,6,208,1,17,254,218,
248,166,1,45,253,39,8,10,255,202,2,233,255,135,245,157,254,88,252,133,253,88,0,103,2,188,235,154,238,114,252,127,253,248,249,122,247,105,248,55,248,27,253,221,249,189,6,190,15,149,
254,106,249,103,0,2,7,109,6,201,255,210,248,223,252,159,1,217,253,10,1,183,0,120,251,213,253,129,252,159,251,154,243,136,0,105,252,172,252,66,254,72,255,105,4,191,252,205,252,65,
249,213,7,23,253,3,251,183,252,69,252,4,240,79,238,4,248,60,253,131,250,21,236,153,239,250,247,76,248,110,252,108,248,134,245,198,236,181,245,250,249,38,251,195,247,118,242,172,246,5,
249,51,252,168,254,164,252,112,249,239,249,199,250,252,252,153,5,252,1,181,243,2,250,194,252,254,0,62,254,173,252,83,250,182,249,144,251,139,251,44,2,220,252,135,255,5,253,176,252,53,
252,193,5,232,6,79,253,216,251,191,252,173,254,57,1,214,2,133,253,113,250,147,251,62,251,108,251,146,253,118,253,101,248,65,237,72,253,101,3,56,254,165,250,5,250,156,244,253,250,255,
2,36,251,100,4,189,3,58,2,228,252,241,254,66,252,253,251,87,1,95,254,184,254,31,255,252,2,55,9,207,254,70,249,91,255,199,2,29,251,179,0,118,10,113,2,187,0,148,4,86,
16,3,8,9,3,92,0,242,0,199,0,4,2,17,10,105,5,16,254,171,4,76,14,145,8,56,1,176,0,97,255,35,4,218,3,187,249,120,0,42,254,64,250,165,244,60,5,251,8,77,
1,98,2,135,2,5,4,156,251,107,0,85,1,92,2,198,250,153,249,148,0,147,1,55,5,31,8,220,253,86,249,244,252,128,3,157,2,97,252,22,246,173,252,50,1,163,254,49,255,141,
7,241,0,53,0,183,2,171,2,88,252,78,4,3,7,80,1,184,0,21,250,50,254,161,253,143,2,135,255,3,1,125,251,15,253,107,5,44,1,77,252,111,253,125,6,78,8,146,2,45,
255,203,4,235,2,152,251,8,254,229,0,146,248,114,252,32,0,171,255,96,2,34,1,248,0,196,0,127,255,162,250,4,1,139,255,35,253,166,253,149,0,63,1,78,2,180,7,194,249,25,
2,135,255,85,0,235,254,158,4,111,5,249,252,7,1,204,255,66,7,134,7,30,11,14,1,160,0,43,8,77,4,142,0,48,251,221,1,157,254,76,253,167,3,97,7,96,4,218,0,240,
254,255,7,176,3,215,2,221,2,55,0,84,251,24,250,132,4,92,0,31,1,135,253,75,2,8,249,90,3,138,2,162,4,94,0,253,250,89,2,34,255,144,1,228,253,11,6,187,0,139,
249,209,0,93,4,58,0,175,247,188,1,209,2,209,1,188,1,73,8,74,15,129,7,1,255,187,5,225,7,123,8,85,0,178,255,126,1,165,9,180,8,251,2,101,7,51,255,227,3,146,
252,60,4,152,0,203,4,218,1,92,5,228,5,169,253,43,8,186,2,181,2,140,253,114,12,190,8,161,252,97,1,210,0,143,252,178,243,169,2,71,2,182,255,184,252,185,248,226,252,124,
255,194,0,244,255,114,4,24,247,3,248,226,255,27,254,17,249,149,2,227,2,104,255,63,0,56,7,2,8,28,3,171,253,203,252,191,0,30,3,2,6,227,0,164,0,166,255,220,5,21,
254,28,249,247,1,67,255,130,254,238,250,0,5,240,5,210,2,248,254,247,255,53,6,86,8,34,4,90,1,197,253,128,0,246,6,246,2,123,254,201,254,19,247,233,241,80,254,10,252,243,
254,79,252,24,242,30,233,221,245,128,1,30,254,52,246,188,239,250,0,145,253,163,1,78,251,105,7,111,3,10,245,181,252,184,253,226,252,12,253,36,7,40,244,168,247,101,253,75,254,31,
254,92,251,86,251,27,253,53,253,174,245,152,255,6,8,12,254,62,255,154,5,230,9,233,6,103,1,52,253,91,4,228,3,2,255,60,2,30,255,241,253,17,2,245,253,156,252,197,247,219,
252,132,244,247,251,6,255,91,0,109,0,31,252,117,255,252,247,183,6,86,255,26,253,185,254,69,0,62,247,64,241,236,249,77,254,66,249,95,233,230,238,56,251,176,253,116,252,195,249,217,
252,143,242,54,251,87,1,186,253,90,251,4,245,91,249,13,254,26,2,228,2,189,253,13,250,165,253,55,255,218,254,84,8,204,6,89,251,104,254,215,254,66,3,75,1,213,252,132,253,175,
1,23,252,101,254,244,3,241,254,96,254,26,251,81,252,4,255,144,5,236,2,49,254,208,248,46,249,238,254,89,2,165,254,93,252,168,245,79,252,224,254,32,254,214,253,113,253,200,249,230,
237,163,251,180,254,155,253,163,251,163,251,121,247,178,252,159,250,72,245,122,3,8,2,200,0,8,255,221,3,176,253,184,253,162,2,98,255,55,0,174,0,125,2,11,7,114,254,103,255,134,
4,240,6,121,250,177,254,153,2,175,252,49,3,244,6,204,14,123,3,111,255,251,254,99,1,247,255,28,0,207,1,157,251,128,251,171,4,128,11,225,2,244,255,56,4,113,253,52,255,133,
1,164,252,180,1,146,248,255,249,219,242,112,0,227,255,88,251,102,1,211,0,222,0,112,254,154,1,117,0,217,2,119,251,102,252,46,0,156,255,80,3,42,10,140,254,193,253,153,3,158,
6,170,1,245,253,170,250,156,0,44,4,89,255,32,254,17,4,206,0,41,1,116,3,24,1,51,249,206,0,124,0,2,5,209,2,88,250,18,0,114,255,170,255,156,254,182,1,102,255,92,
254,207,0,134,253,102,248,144,249,122,4,12,3,97,254,59,251,20,3,174,2,116,254,140,0,27,253,184,241,130,249,51,1,148,0,231,255,97,255,159,3,138,255,103,0,240,0,220,7,240,
253,56,249,224,253,25,0,185,255,54,2,127,11,13,251,245,1,224,0,178,1,208,253,110,3,139,6,4,0,248,0,244,253,134,9,133,7,120,6,0,1,228,7,105,14,21,6,14,2,128,
255,163,255,119,251,113,253,130,6,5,6,167,1,214,252,1,253,16,9,211,4,229,1,245,255,199,255,220,252,41,250,207,4,137,1,143,255,91,249,166,4,195,254,244,1,147,255,204,9,59,
2,0,248,28,3,14,2,233,2,252,248,3,8,14,5,179,254,43,3,11,8,21,3,172,245,98,0,160,2,67,3,153,2,124,9,115,11,21,3,30,5,198,12,164,9,46,10,154,0,41,
2,235,2,4,10,196,7,51,253,135,3,28,3,174,3,124,250,138,3,188,5,225,1,46,253,2,8,183,10,65,250,147,1,18,1,58,7,96,249,64,1,246,4,77,1,203,3,193,249,108,
247,198,244,123,2,35,254,167,249,6,253,133,252,25,2,102,1,123,1,11,255,208,3,148,249,116,253,95,4,221,0,178,250,255,0,207,255,202,0,17,2,203,9,118,7,37,4,238,0,58,
4,244,3,13,8,152,9,177,2,227,0,190,0,109,14,168,8,209,253,199,1,64,2,11,3,11,252,230,4,30,4,127,0,251,251,92,255,225,6,252,7,212,2,144,252,52,252,177,254,50,
7,187,3,247,255,30,2,9,250,158,246,80,255,107,253,141,254,221,249,129,240,38,235,16,249,86,255,11,251,245,242,102,240,95,0,28,255,70,253,32,249,167,6,78,4,101,249,195,254,23,
255,236,254,187,253,166,5,175,253,199,2,74,254,242,253,110,254,141,253,30,255,47,4,158,4,193,253,98,2,171,2,204,254,25,4,94,6,49,6,229,5,82,255,232,254,249,3,18,3,55,
254,170,0,20,252,182,255,176,9,123,1,112,1,250,254,245,253,30,241,117,250,189,251,216,254,205,252,155,246,148,1,77,249,77,0,17,255,202,0,225,252,235,255,86,1,166,251,233,0,42,
2,153,252,212,239,141,243,234,254,207,2,161,0,20,247,39,253,112,251,180,1,97,7,48,4,195,253,175,251,244,254,29,1,0,4,212,1,150,2,92,253,153,255,207,2,216,0,118,4,143,
5,113,255,126,4,220,1,253,2,91,2,179,254,96,0,20,9,90,255,186,253,37,2,192,255,188,0,137,248,173,254,126,253,20,0,45,252,207,253,163,251,127,249,251,254,90,0,219,251,116,
252,88,247,176,252,111,0,86,0,243,252,127,254,167,252,31,249,130,0,102,254,27,255,166,254,77,254,236,254,195,3,252,249,82,239,62,1,50,3,14,1,79,2,95,7,130,0,29,253,239,
1,41,1,129,6,60,5,107,3,164,3,7,1,46,7,70,9,53,10,209,0,82,0,191,253,69,245,22,3,129,7,181,7,240,0,138,253,133,0,65,1,17,1,182,0,243,0,235,250,161,
0,138,4,235,8,220,0,35,255,112,6,143,1,70,255,185,2,208,2,108,8,14,250,217,251,158,250,213,0,54,250,131,246,223,254,162,1,13,1,73,1,65,6,38,0,195,2,241,255,151,
0,101,1,9,0,110,0,229,9,11,1,192,1,218,7,136,10,83,1,62,1,242,0,35,5,73,6,46,1,0,255,31,1,1,0,189,0,90,2,103,2,31,251,83,0,34,250,225,3,36,
11,170,253,2,2,203,0,192,253,49,250,229,0,228,1,226,0,176,255,15,250,7,249,164,248,185,1,194,254,189,250,215,251,162,0,243,2,224,0,86,6,163,254,242,241,240,245,110,0,130,
1,39,255,101,251,19,2,102,254,71,1,19,5,195,13,164,1,61,251,47,0,198,1,76,254,46,0,70,12,138,255,54,1,46,0,10,1,128,253,10,255,235,2,27,3,83,5,254,253,71,
7,100,6,159,1,222,253,39,8,118,14,234,7,46,2,107,2,16,255,237,251,180,250,134,4,152,1,115,251,108,254,131,253,181,6,189,3,103,1,147,253,198,254,244,255,75,252,210,1,113,
0,118,255,220,249,151,4,14,2,109,3,51,252,174,8,252,6,169,252,28,2,244,2,196,4,36,244,223,1,132,2,80,5,225,6,210,7,91,4,101,250,206,1,8,1,109,4,43,3,237,
5,160,5,195,255,151,5,48,20,89,11,43,7,163,1,94,3,184,255,57,8,62,10,203,0,92,255,90,255,189,7,136,253,83,2,33,1,190,255,184,246,97,1,104,10,75,255,146,0,92,
249,225,255,163,248,91,254,232,0,230,2,219,1,91,247,69,250,155,253,82,255,143,244,64,243,220,254,242,251,99,0,123,3,123,4,44,255,3,2,86,253,59,4,9,10,37,255,156,247,236,
254,35,0,240,1,140,2,31,7,170,4,159,0,51,1,63,10,200,10,30,5,254,2,254,255,244,1,241,2,49,11,68,4,216,252,75,255,49,5,163,4,216,253,214,0,113,255,40,253,221,
248,81,255,99,6,81,2,154,253,71,246,167,252,199,255,36,2,138,255,196,253,176,0,229,249,45,245,133,255,203,0,210,254,144,249,54,244,211,244,46,255,84,254,25,251,88,247,36,243,75,
254,179,254,93,248,247,239,249,1,209,4,177,254,233,255,110,0,2,254,213,252,204,2,58,255,177,14,19,6,168,3,237,1,196,254,163,2,244,8,111,2,140,249,121,254,188,250,44,250,216,
5,99,10,154,6,118,254,73,249,188,253,213,8,47,8,119,255,115,252,13,248,23,0,236,6,88,253,69,254,121,2,183,254,142,239,195,249,86,253,196,253,239,246,71,243,145,4,226,252,66,
254,170,249,5,255,20,250,199,252,41,255,9,2,165,5,215,253,46,247,227,243,132,254,87,2,1,5,124,0,88,249,120,254,69,1,30,4,151,8,192,0,55,252,164,254,148,2,137,2,22,
5,181,1,97,255,176,0,196,254,2,4,161,1,183,1,16,255,254,1,78,5,7,254,53,1,130,255,237,0,155,0,215,11,157,1,37,253,65,255,235,252,152,0,153,245,103,254,75,254,60,
254,148,244,23,251,194,251,53,252,38,255,225,0,14,253,230,254,87,247,243,252,208,0,217,2,120,254,135,252,140,252,165,255,93,4,216,250,163,254,46,1,47,255,68,1,211,7,155,249,178,
242,212,255,164,255,193,254,158,254,143,3,96,255,241,253,69,255,89,0,169,7,219,5,254,1,154,255,64,254,246,8,177,5,135,3,165,255,139,255,121,247,66,241,237,2,48,6,213,255,94,
251,39,252,81,1,9,1,136,0,49,255,101,254,227,248,142,252,128,255,95,255,210,253,97,0,1,9,50,2,172,255,178,252,14,4,90,9,180,251,119,253,144,255,213,0,175,246,172,248,122,
255,120,255,2,0,14,4,222,6,0,254,41,255,59,255,93,2,8,0,126,255,156,2,159,3,70,255,112,2,110,9,238,6,34,255,130,255,109,4,145,7,61,6,211,254,40,254,241,254,181,
253,40,0,118,254,111,0,133,255,196,1,141,243,173,1,14,2,119,253,18,0,250,1,222,254,98,249,141,1,193,255,161,1,163,251,4,247,173,248,176,253,136,254,77,248,147,252,102,251,98,
0,245,255,160,3,228,7,30,252,234,242,133,253,72,1,27,1,214,250,75,1,141,1,50,0,24,2,43,7,8,12,149,253,156,254,153,0,9,1,231,254,3,5,43,6,110,0,89,2,6,
3,122,2,218,253,203,0,117,254,227,3,3,3,123,252,134,4,154,0,6,250,92,253,210,8,145,14,221,2,226,255,132,2,3,252,173,249,173,254,210,0,247,250,172,250,13,243,57,253,83,
2,162,0,182,3,128,252,228,253,182,252,201,0,196,252,224,252,131,252,85,253,155,1,138,2,33,1,96,248,224,10,184,1,160,0,196,1,126,8,244,0,127,250,97,0,48,1,59,9,183,
0,55,6,242,255,85,0,251,1,190,0,80,4,61,1,155,2,139,252,37,252,148,6,96,9,174,3,228,255,7,254,164,2,112,1,70,6,140,1,218,254,135,249,143,3,239,3,213,251,137,
255,24,2,142,251,92,241,226,2,204,0,28,1,225,252,16,246,176,250,205,250,245,254,140,246,72,253,53,253,209,249,69,255,45,2,49,254,182,254,35,255,134,249,13,255,254,2,38,255,3,
255,199,247,198,252,242,1,49,5,5,250,96,243,246,248,0,255,94,250,19,251,28,3,123,12,18,2,48,254,218,2,203,8,30,1,169,1,232,254,253,1,13,2,253,2,247,9,214,253,105,
1,110,2,223,10,246,254,90,253,28,255,1,252,194,249,186,244,68,2,112,1,233,251,74,245,159,248,83,0,80,3,92,255,165,254,94,3,10,2,15,249,21,253,97,0,168,1,60,254,103,
249,98,248,190,255,119,0,120,247,159,250,26,245,44,252,193,254,249,254,204,241,145,251,213,7,189,255,23,4,156,255,201,2,49,1,6,0,159,255,211,11,148,10,42,254,191,254,180,255,209,
2,29,8,105,8,44,254,113,254,140,253,124,247,203,2,12,7,116,3,101,255,43,251,151,254,69,7,108,8,132,0,234,254,204,249,163,253,251,8,240,2,39,255,105,1,27,5,46,245,30,
249,250,253,31,255,31,250,61,242,40,1,65,0,250,254,16,249,242,0,199,253,82,251,110,0,86,1,253,7,70,5,0,255,30,250,241,254,26,3,156,3,57,3,225,248,251,252,246,0,136,
4,92,9,245,3,55,254,194,254,80,3,64,3,160,8,21,2,113,0,133,255,65,255,244,1,227,2,92,255,244,254,137,254,72,7,78,0,197,255,6,0,155,0,76,2,159,8,92,5,180,
253,230,254,125,251,223,255,250,249,46,3,240,255,82,254,154,247,212,247,28,252,78,253,53,255,38,0,138,255,30,251,59,249,108,253,10,255,237,255,179,0,149,251,103,253,76,255,79,5,203,
248,46,250,48,254,191,254,71,255,243,2,156,249,30,243,175,255,126,255,248,252,53,251,254,0,104,254,189,252,62,0,71,254,57,2,56,3,27,2,168,255,0,253,66,8,2,7,86,4,208,
255,200,0,85,249,84,237,157,253,176,3,119,255,120,250,65,252,131,255,84,0,2,0,148,254,121,255,28,250,26,251,81,255,170,255,65,255,201,255,85,9,236,3,13,255,119,252,56,2,156,
11,70,254,158,252,104,255,179,2,185,247,58,246,210,252,115,255,183,0,244,1,34,3,90,251,90,254,97,255,184,0,0,2,104,254,58,0,248,2,87,255,233,2,20,9,206,7,112,0,105,
255,242,2,4,6,53,6,123,255,93,253,87,255,3,254,231,253,106,250,148,0,151,255,241,0,251,243,255,2,239,4,205,253,31,255,215,255,85,254,154,246,163,0,97,255,110,2,49,252,101,
245,213,247,147,253,171,254,41,247,77,249,148,250,207,254,223,255,129,4,218,5,245,250,148,240,8,252,49,1,14,3,15,254,153,2,0,1,26,0,171,0,34,8,128,11,180,252,158,254,164,
1,168,2,39,254,237,4,53,6,223,0,148,2,101,4,247,2,201,255,220,1,193,255,42,3,80,3,135,254,100,6,56,1,183,251,98,2,107,11,46,14,6,4,130,0,65,2,46,250,226,
249,65,0,205,1,27,249,191,250,41,245,66,0,245,3,39,1,1,1,67,254,175,3,227,254,249,1,111,254,234,255,87,248,46,254,193,2,177,3,61,0,197,252,131,12,63,0,177,1,219,
2,118,5,95,251,198,252,11,2,27,2,3,8,121,255,75,5,207,251,39,1,15,3,46,2,195,4,203,3,119,3,4,254,83,255,158,11,208,9,132,5,182,0,109,0,25,3,248,0,106,
5,107,1,248,254,147,250,63,7,110,3,178,254,192,0,246,0,99,248,149,251,187,9,254,0,167,1,193,251,149,253,147,2,64,0,121,0,193,251,69,2,54,254,83,249,10,255,60,1,127,
248,72,244,142,254,105,251,70,0,153,3,217,4,157,2,13,0,216,254,85,3,70,10,62,3,113,249,121,251,253,255,120,254,206,254,137,4,247,9,187,1,242,254,67,3,245,6,81,2,168,
4,32,0,229,1,32,3,179,11,29,10,67,254,72,1,55,7,109,9,54,251,112,254,243,255,212,250,114,243,25,247,168,5,59,3,25,253,39,241,165,248,73,255,234,3,60,0,146,254,76,
3,72,0,183,248,105,255,12,1,80,0,156,251,220,244,76,248,147,0,158,255,8,249,62,250,216,245,226,255,28,255,168,250,43,240,139,0,249,9,205,0,114,2,211,3,9,3,200,253,135,
2,234,1,127,18,150,13,173,0,18,1,216,0,84,6,70,10,76,3,182,251,227,255,251,253,96,251,250,6,195,10,49,8,31,1,163,250,169,0,115,13,109,11,96,1,15,0,246,254,142,
5,161,9,9,0,204,0,244,6,237,2,61,245,37,254,20,0,140,0,224,248,196,246,126,7,170,1,244,0,237,252,213,4,138,253,92,0,45,1,90,4,131,8,242,1,26,253,173,249,217,
0,123,3,140,5,118,4,82,250,138,0,98,3,50,7,198,7,175,1,124,255,99,0,134,4,70,5,143,6,139,2,21,1,204,0,56,253,195,1,60,3,74,3,80,0,194,4,26,6,61,
1,1,3,18,0,212,2,74,3,237,14,141,0,75,255,3,0,12,254,35,254,253,248,13,255,226,255,32,254,53,245,89,253,233,250,188,253,181,255,13,0,81,252,162,0,168,247,87,254,36,
0,48,2,13,253,179,249,202,251,184,255,29,2,146,250,145,0,99,255,123,255,14,1,228,0,2,243,184,247,213,1,130,255,58,253,129,0,97,1,88,249,152,253,209,255,147,2,231,8,193,
6,218,2,146,255,122,0,74,12,159,4,74,2,10,0,152,254,77,244,116,245,15,5,155,7,143,255,33,250,56,254,35,2,28,255,105,1,92,255,149,251,245,251,67,255,89,4,145,255,251,
254,59,6,212,12,203,254,19,1,167,254,220,6,34,3,19,251,85,253,195,255,8,254,111,244,104,249,139,0,217,254,38,0,198,8,72,0,63,253,109,253,152,255,210,3,171,3,177,254,203,
6,88,1,39,0,86,5,222,8,211,3,238,0,20,0,203,3,26,5,31,4,177,253,244,254,238,254,195,255,3,250,61,254,218,251,249,255,168,252,193,248,251,9,82,252,240,255,109,255,160,
2,127,248,190,253,15,3,65,0,186,1,15,247,253,247,94,247,168,255,53,254,174,249,125,254,177,252,136,255,110,0,241,3,12,254,214,239,34,242,228,254,117,1,136,255,177,254,191,5,192,
254,151,0,229,1,29,11,183,1,84,251,65,0,235,0,5,255,58,0,26,11,52,255,129,0,172,2,2,2,158,253,108,0,56,3,1,1,78,3,62,254,6,6,197,6,217,0,209,253,132,
6,246,17,63,8,254,1,150,0,137,249,250,248,238,248,26,5,200,0,175,250,226,247,124,251,89,3,224,1,12,1,110,254,167,0,157,254,89,253,212,0,39,255,216,252,83,250,241,0,65,
255,210,1,57,250,193,8,155,5,165,250,8,1,97,3,204,255,55,248,92,0,31,0,27,4,67,2,95,3,37,252,1,248,210,0,225,1,86,4,53,4,211,8,233,4,125,255,184,7,54,
15,83,8,198,5,204,0,255,2,17,0,54,5,104,3,143,0,29,255,149,5,159,5,1,252,209,1,160,0,17,252,82,250,101,10,101,2,111,255,217,254,199,248,23,254,224,254,59,7,123,
0,58,4,13,7,63,250,124,254,187,254,74,255,103,249,94,252,107,251,224,252,169,0,27,1,46,3,196,250,37,252,166,254,102,3,0,2,105,253,203,252,68,6,177,0,187,255,149,0,11,
12,225,6,156,1,40,1,176,5,9,5,11,8,192,2,159,0,26,2,169,5,156,13,144,255,115,0,226,0,234,8,127,254,49,253,129,1,156,0,147,252,191,251,172,6,56,6,64,3,39,
253,126,253,69,255,17,2,99,0,156,0,29,2,1,251,137,242,156,251,189,0,187,255,91,252,76,246,31,247,115,250,132,0,253,253,170,2,69,250,72,253,5,0,226,1,4,252,117,0,152,
9,72,251,97,0,128,255,92,253,252,248,108,255,74,0,65,4,68,6,64,0,251,3,22,254,185,0,56,7,172,8,224,1,199,1,155,3,32,0,53,9,144,10,38,5,63,5,162,0,37,
1,63,8,69,11,248,2,244,1,74,254,116,1,92,10,107,4,71,2,140,0,235,2,204,249,231,255,173,254,223,254,160,255,220,251,121,8,135,1,168,5,146,0,108,2,133,254,52,255,132,
0,118,253,65,2,65,254,230,249,128,245,219,248,65,0,43,3,140,6,57,252,208,255,164,253,179,2,20,7,173,3,20,254,25,253,66,0,27,2,245,0,135,0,89,3,62,0,197,254,65,
1,231,1,148,2,52,4,243,255,110,2,254,0,143,5,117,0,38,253,59,2,64,13,140,0,77,253,190,2,225,255,39,253,95,252,87,1,208,0,130,2,68,252,81,253,183,249,129,255,43,
254,32,0,222,253,41,0,82,246,40,254,188,0,15,0,203,254,35,252,168,253,93,248,255,255,22,252,243,255,96,254,29,255,135,254,37,255,129,245,241,247,205,2,132,1,11,0,199,1,149,
0,53,248,65,251,109,0,241,0,78,5,205,5,61,4,173,1,229,255,243,6,131,5,65,2,76,254,179,0,93,251,203,249,33,6,53,14,58,5,231,255,187,255,249,255,11,252,162,2,109,
255,26,255,247,253,46,2,227,9,194,2,183,255,89,3,75,10,45,252,26,7,178,0,184,2,143,0,129,254,170,250,91,250,179,255,104,250,92,252,81,1,43,253,116,254,132,2,200,252,193,
252,73,251,32,253,150,255,46,1,115,255,101,12,37,3,160,255,171,1,191,5,171,2,65,0,23,252,95,255,167,3,177,0,14,249,141,252,29,255,41,0,102,251,199,0,250,246,32,251,95,
255,235,253,41,5,235,247,47,255,124,255,162,255,28,246,225,0,26,1,67,254,49,255,185,249,176,247,171,248,197,254,202,1,90,254,214,250,126,253,3,250,113,250,52,255,151,251,174,236,150,
243,218,253,137,254,179,254,115,2,63,2,130,253,59,0,77,255,246,5,1,253,19,250,142,252,3,255,119,254,24,4,10,9,49,247,134,251,46,255,167,254,3,252,86,1,222,3,51,254,255,
254,252,249,3,2,66,8,81,5,52,255,96,4,183,12,156,5,148,1,200,255,101,253,206,247,124,254,118,8,161,7,90,255,84,247,220,252,145,2,99,255,79,0,79,254,132,255,240,248,84,
2,176,2,84,255,221,252,60,0,214,0,223,250,160,1,248,253,129,7,39,250,209,247,159,252,105,255,83,251,174,250,37,253,189,247,186,252,135,255,82,3,245,243,62,248,99,255,140,255,225,
0,57,6,58,11,151,4,236,253,12,4,40,6,229,5,67,3,254,253,146,255,71,1,179,5,59,1,48,3,14,0,129,1,103,253,9,252,22,253,11,255,172,255,53,0,19,6,146,255,134,
1,215,1,54,254,151,246,222,255,136,15,48,3,176,255,166,249,131,247,202,248,65,4,198,0,25,254,234,255,235,243,64,244,228,249,244,255,164,249,255,243,28,238,162,248,28,255,107,252,249,
240,87,249,252,3,237,3,208,255,202,2,2,8,9,8,27,0,32,253,182,1,252,4,86,4,39,254,160,253,247,255,174,7,58,2,10,246,113,250,116,251,79,1,44,251,90,252,205,3,192,
3,44,0,108,2,184,8,151,16,16,10,142,3,43,255,96,3,93,10,37,3,94,251,72,0,111,255,181,249,214,253,18,252,152,255,248,254,27,249,78,239,208,249,16,6,173,0,107,252,17,
246,159,2,180,1,226,3,6,255,4,10,4,7,59,251,25,1,169,0,146,0,84,0,137,4,48,246,76,251,25,2,116,2,169,252,34,249,12,251,239,0,166,1,45,253,131,5,0,8,57,
1,49,3,127,6,103,14,247,11,202,2,7,1,95,9,6,8,85,5,250,4,161,0,121,3,128,5,162,3,125,253,47,253,230,0,105,253,133,254,119,255,70,6,74,5,8,1,188,3,6,
2,161,10,186,1,190,0,178,254,106,3,47,249,27,248,105,255,125,255,123,248,215,239,44,250,35,254,94,0,54,252,148,254,213,246,216,249,170,252,132,1,72,254,37,248,148,245,16,255,48,
0,200,254,37,2,151,251,242,2,20,0,251,0,103,0,230,9,63,254,235,250,234,255,151,1,92,4,158,247,165,251,138,251,141,1,251,253,203,0,75,4,9,255,209,255,57,0,17,255,101,
4,126,10,43,1,17,253,12,255,205,253,136,254,28,1,205,255,226,252,245,251,37,3,57,1,242,254,196,254,132,254,132,243,46,248,250,2,226,255,116,0,226,254,222,253,75,255,6,3,97,
252,60,0,62,4,234,4,44,1,7,0,201,254,139,252,87,2,4,255,82,253,117,2,92,6,147,1,12,255,143,249,16,0,89,0,182,252,250,253,120,10,164,4,249,255,35,10,143,13,189,
5,185,0,46,0,7,253,67,1,43,2,252,0,89,1,41,0,227,8,128,7,74,2,190,254,32,0,228,255,95,2,181,9,35,250,53,255,52,255,113,254,25,248,66,0,119,7,36,0,37,
3,181,1,190,0,251,247,170,255,26,0,61,255,173,1,70,251,192,254,14,0,201,5,140,6,111,1,64,249,2,253,42,1,59,1,71,250,186,251,229,251,215,255,192,252,221,250,219,2,15,
254,84,1,11,255,134,250,163,242,168,4,238,2,150,255,25,253,139,253,19,255,197,254,240,2,55,254,18,3,219,251,145,0,34,5,115,255,105,249,130,252,157,6,6,3,14,255,242,254,231,
252,122,249,209,247,86,1,104,255,233,246,144,255,228,254,183,253,175,255,156,0,99,253,27,255,35,251,78,248,100,255,12,253,104,251,54,252,180,2,252,254,161,2,38,252,54,247,39,250,252,
254,90,255,33,255,155,4,27,252,219,251,210,255,252,0,222,5,208,12,63,3,148,253,96,255,196,1,23,2,120,0,148,6,223,1,169,253,24,6,255,16,208,7,149,6,95,255,113,4,50,
4,72,3,133,3,0,255,16,254,46,251,102,4,106,255,162,3,135,255,146,255,221,249,144,4,40,8,103,253,173,255,144,248,188,253,151,251,58,2,188,255,143,0,25,253,79,245,72,255,110,
254,159,253,136,245,234,251,54,254,37,253,216,255,18,5,158,8,10,0,158,248,240,252,155,2,184,7,34,2,248,252,142,254,233,255,103,2,70,4,225,4,36,252,222,255,135,253,252,252,50,
253,247,5,86,3,253,255,180,255,169,2,170,9,233,3,141,2,65,253,51,12,224,11,97,4,109,4,2,0,247,251,125,253,111,6,30,4,188,254,66,253,11,249,172,241,203,252,248,3,245,
255,205,245,122,243,228,245,156,2,221,3,182,252,9,3,161,4,24,9,154,0,9,0,155,3,137,4,38,250,246,249,149,255,197,0,129,254,59,245,95,252,66,249,253,255,24,251,104,251,253,
243,140,246,209,1,93,255,48,3,194,6,153,13,132,1,20,0,83,7,166,8,214,16,90,3,127,0,64,2,75,3,147,252,184,249,40,255,85,0,179,255,240,252,188,255,80,3,76,3,117,
252,232,245,208,3,133,8,218,4,136,0,39,255,61,3,98,8,222,7,170,254,98,5,211,251,117,253,92,0,231,255,182,0,166,4,49,250,55,233,32,243,188,255,202,255,192,245,243,244,43,
246,73,255,252,0,146,1,207,13,19,10,80,250,16,253,219,4,12,12,36,12,216,251,240,247,26,1,140,3,32,2,171,254,189,249,209,253,174,2,6,3,150,248,165,1,253,5,229,0,72,
255,90,255,131,11,40,6,136,255,57,0,100,11,164,9,141,251,69,1,204,0,90,0,7,245,99,249,67,255,124,2,29,252,14,248,240,250,70,254,57,0,161,0,90,254,219,245,195,245,97,
251,100,255,122,255,142,250,57,249,15,252,89,0,98,0,225,0,163,2,20,5,75,0,91,0,18,1,49,6,121,246,133,251,24,255,79,0,196,0,243,252,213,253,60,248,199,255,130,0,19,
4,71,1,49,4,185,1,53,0,203,0,119,7,155,14,143,6,125,2,23,0,81,3,54,3,180,5,144,255,75,0,166,1,240,4,96,254,92,0,102,0,175,254,130,244,74,1,152,5,15,
255,22,0,245,255,114,251,113,4,186,10,113,1,233,1,180,4,166,6,130,255,116,0,46,0,132,254,102,0,200,249,172,250,221,253,211,1,37,2,20,252,191,247,130,253,31,0,121,253,211,
2,42,19,53,5,28,255,128,3,197,5,200,2,135,0,173,0,248,255,130,2,100,1,178,4,14,3,36,255,107,4,187,4,114,3,238,246,207,249,31,0,214,5,84,0,171,243,158,0,147,
0,185,253,177,248,49,7,100,10,206,0,220,255,171,0,81,1,153,248,242,0,9,255,169,255,123,251,134,249,156,255,250,255,196,255,41,2,158,253,26,244,37,246,135,255,131,255,107,248,130,
246,225,250,170,255,201,255,77,254,95,2,142,255,90,5,30,0,140,253,42,252,52,13,131,2,199,250,173,255,49,0,8,0,20,1,182,9,39,255,140,0,30,253,117,4,246,8,238,4,155,
255,18,255,185,6,161,3,79,0,39,255,221,255,44,252,164,249,248,6,213,10,140,255,91,255,81,252,159,0,36,0,173,254,194,254,135,253,87,248,55,245,249,254,137,255,13,254,28,254,104,
1,116,251,137,253,215,252,16,252,47,249,173,250,238,0,121,255,228,1,200,252,23,253,214,1,134,253,165,1,168,7,139,4,105,251,254,248,146,255,206,2,7,255,202,8,192,6,112,0,1,
2,154,9,179,9,111,12,85,2,147,255,150,2,223,5,89,9,25,2,220,1,119,254,61,5,222,253,103,5,66,1,159,255,108,250,103,6,200,9,158,247,146,0,108,252,197,254,202,247,213,
3,93,5,174,255,133,251,144,242,53,1,149,253,70,1,191,251,174,252,234,255,193,250,122,254,209,255,61,5,116,255,186,243,22,246,229,253,176,2,131,255,11,250,137,255,90,253,189,255,182,
0,55,7,131,249,132,253,99,2,163,255,137,0,190,8,200,5,247,248,226,255,124,251,166,6,86,4,123,0,136,1,19,2,255,5,146,252,243,1,58,6,230,255,88,251,177,7,96,8,100,
0,165,1,24,254,73,248,107,249,20,255,105,5,236,255,226,247,27,244,107,253,117,4,107,2,13,0,135,1,222,0,178,3,196,251,222,255,250,1,150,255,188,248,126,255,41,254,156,0,25,
250,254,248,1,249,3,249,222,255,74,254,209,251,197,243,214,0,217,0,238,0,126,4,65,8,196,6,187,251,192,255,233,6,61,12,194,5,70,255,173,254,196,1,28,2,246,254,86,254,214,
3,166,255,202,255,159,253,98,6,85,6,36,3,120,251,200,254,182,7,148,7,207,6,213,255,230,2,216,1,112,16,16,4,200,250,177,255,190,251,166,255,98,0,246,1,214,255,29,2,128,
237,108,236,136,252,36,255,114,253,93,249,124,246,171,248,10,1,16,0,20,5,222,8,103,250,255,245,248,251,84,4,103,10,199,1,68,243,93,245,59,0,218,1,75,4,36,254,31,249,186,
254,18,1,60,253,30,250,45,10,101,3,94,0,200,254,163,2,10,13,23,1,65,0,216,0,38,10,240,1,108,1,251,2,134,0,255,252,118,251,224,0,88,1,232,3,66,251,220,250,48,
248,98,252,172,2,124,0,168,249,117,248,50,247,188,254,170,1,157,254,36,247,38,254,189,254,132,1,150,0,170,0,0,5,10,2,76,254,106,255,133,3,121,255,213,245,68,254,79,255,112,
0,181,252,129,253,52,244,52,251,4,0,125,1,12,3,138,253,136,6,115,0,78,0,223,2,95,12,163,8,214,4,165,1,222,255,231,2,178,5,196,0,95,0,31,0,138,1,176,254,44,
252,228,255,219,255,100,252,123,247,239,6,193,2,68,1,10,0,194,253,164,248,37,7,20,10,54,255,11,2,68,4,205,1,130,252,232,0,12,0,106,1,110,255,38,247,59,252,177,253,74,
1,179,255,242,246,81,248,54,252,30,0,192,253,61,8,163,18,144,255,209,254,202,4,70,6,44,6,216,3,250,0,59,0,69,2,211,4,182,8,207,2,153,254,235,4,6,4,44,1,78,
247,190,254,114,0,114,6,22,253,0,246,192,3,32,1,114,253,187,252,87,12,126,8,20,1,154,0,216,1,202,255,110,252,88,2,236,255,114,255,171,250,184,251,176,255,56,254,174,0,38,
2,159,252,115,244,109,247,179,0,80,0,22,249,116,248,31,252,65,1,174,0,200,255,233,1,203,1,128,5,60,1,136,254,126,255,74,15,99,0,62,254,148,0,247,1,230,253,155,3,157,
8,177,255,36,1,207,0,202,6,111,6,16,6,103,0,243,0,92,8,185,6,94,2,123,0,70,255,205,250,44,249,4,6,38,11,41,0,24,0,161,252,34,4,236,1,176,255,205,254,49,
254,113,249,252,244,15,0,235,255,23,255,164,253,33,254,163,250,242,252,167,252,166,252,9,249,156,250,176,2,187,255,9,2,111,251,225,250,187,2,204,253,6,1,168,5,154,4,136,248,52,
249,118,255,137,2,255,253,135,9,41,6,137,255,99,1,31,10,244,13,83,11,65,1,75,255,106,2,179,1,59,4,254,0,112,1,220,253,63,5,62,254,173,5,67,2,69,255,39,251,229,
5,132,11,160,247,146,255,131,252,52,0,141,249,242,1,57,5,78,255,19,250,74,241,113,255,140,255,203,1,173,250,33,251,244,1,51,254,247,0,107,255,131,5,207,3,139,247,235,245,219,
252,183,2,254,255,240,247,2,254,255,252,111,255,141,253,140,7,165,249,125,253,121,2,156,255,98,255,215,6,32,9,119,247,156,255,165,251,190,5,203,6,14,2,78,0,39,3,104,3,252,
243,119,253,17,3,182,255,36,246,159,2,10,8,94,6,200,1,214,253,150,253,73,253,41,253,185,3,229,255,2,248,231,242,23,243,9,1,157,2,32,255,215,252,19,250,67,0,214,251,242,
255,49,255,81,255,99,248,167,2,38,255,2,1,36,250,162,249,254,249,91,247,235,255,93,253,7,255,168,242,23,251,101,0,91,1,79,3,46,5,217,9,76,254,246,255,139,6,189,9,163,
11,94,255,68,254,13,3,133,2,81,2,93,2,160,2,212,255,229,2,0,254,248,5,2,4,69,2,206,250,208,250,197,5,186,5,232,5,214,255,216,2,229,255,98,9,23,9,22,253,121,
1,62,251,185,2,7,255,252,255,200,255,242,2,70,247,99,235,156,253,132,255,109,255,67,246,179,249,235,245,33,253,197,255,85,1,215,10,242,255,131,250,24,253,27,3,46,9,195,9,216,
249,180,245,218,255,221,1,13,6,61,4,34,250,45,253,85,0,125,0,187,247,107,2,184,5,224,255,66,255,169,255,216,7,233,6,182,254,46,0,49,9,192,6,216,254,227,1,252,255,54,
1,134,247,114,254,5,255,39,1,20,251,111,248,242,250,231,249,49,254,17,0,83,252,253,239,191,246,214,248,69,0,16,255,235,249,130,248,197,253,168,254,25,0,21,1,7,0,42,3,181,
254,85,255,17,2,202,6,237,244,193,247,133,0,39,0,104,255,89,249,80,252,148,244,154,0,113,0,220,5,237,1,99,1,247,2,45,0,68,0,119,5,137,17,177,2,1,2,205,254,88,
0,42,3,84,9,67,255,43,0,64,254,166,3,9,254,56,1,5,0,84,255,105,242,31,253,197,6,92,0,48,0,12,0,180,251,23,252,122,10,227,3,226,1,109,4,84,3,124,254,20,
254,59,0,219,252,54,2,169,252,6,251,109,255,69,2,4,4,182,250,66,245,134,253,58,0,198,254,157,3,245,14,66,11,44,0,91,1,185,13,115,11,187,9,212,1,68,0,214,0,176,
2,244,7,63,6,254,0,1,3,125,11,1,4,84,254,217,252,70,0,190,0,126,6,96,247,154,248,254,1,26,255,82,246,155,254,178,10,20,4,62,0,175,0,16,4,207,251,133,251,91,
0,164,0,8,252,146,246,162,250,17,255,52,0,193,5,148,255,29,249,23,245,197,253,31,0,148,0,182,249,3,253,88,255,30,0,58,253,2,255,88,0,210,2,213,1,228,254,239,249,135,
254,101,13,150,254,17,0,210,253,2,5,235,255,48,6,75,3,179,0,208,1,220,254,193,4,52,2,7,0,175,248,200,2,64,10,226,5,63,1,60,0,229,254,27,249,32,250,135,3,28,
0,239,248,227,255,153,252,1,2,86,0,158,0,150,252,23,252,183,248,21,250,32,0,118,254,209,253,158,253,58,0,104,254,113,3,237,249,14,254,44,250,127,253,22,0,137,255,96,2,219,
249,180,251,73,1,143,1,154,2,224,5,40,8,204,252,32,0,131,3,216,6,251,254,100,8,34,3,242,255,216,5,32,14,198,13,237,5,12,0,210,3,118,4,151,253,208,2,44,1,220,
253,95,252,85,9,16,252,213,0,254,255,60,2,52,251,57,1,239,8,198,252,250,0,126,247,57,255,151,248,32,255,230,255,255,253,227,247,77,239,64,254,191,255,217,253,135,241,115,248,217,
255,24,253,215,255,101,2,24,10,9,5,113,250,131,251,166,2,17,7,228,0,165,246,36,255,198,255,58,1,251,251,226,7,76,253,205,254,135,253,222,255,98,255,149,2,39,8,212,255,141,
5,57,249,55,9,64,7,236,255,32,255,174,2,23,6,226,249,216,0,235,255,7,249,121,241,108,5,245,8,225,2,121,255,239,249,31,253,76,248,166,253,235,255,60,250,244,238,218,239,14,
245,220,0,63,252,237,250,40,255,212,255,116,0,248,255,8,3,112,0,194,255,13,252,88,0,175,255,13,4,100,249,246,250,223,253,241,255,222,2,200,249,208,254,32,245,148,252,32,255,254,
0,166,3,140,5,101,5,224,255,68,1,74,8,221,11,127,9,253,255,27,1,138,4,204,5,109,2,183,255,222,255,226,250,231,255,189,251,237,1,88,2,103,253,208,241,181,240,75,253,207,
2,198,255,50,250,116,1,102,4,159,5,150,4,167,0,55,10,196,247,205,251,22,255,172,255,59,254,23,4,20,250,115,235,48,251,101,0,162,255,100,241,120,247,244,252,167,255,147,252,154,
1,187,12,165,4,253,252,197,3,228,8,235,13,149,8,147,255,151,255,118,11,125,4,19,0,69,4,127,254,28,3,73,1,13,3,123,248,155,253,167,255,162,253,50,255,132,252,109,1,50,
3,94,254,172,253,184,6,247,15,72,1,178,255,206,252,161,4,220,248,2,251,63,0,121,0,25,248,245,236,39,253,242,252,215,255,250,252,14,250,54,245,120,248,178,254,174,255,229,253,146,
255,77,252,208,0,4,0,132,1,102,5,195,1,156,1,241,255,129,255,210,2,63,8,207,255,151,249,41,0,184,0,113,3,248,249,67,255,228,253,68,3,131,253,219,1,46,6,225,254,77,
0,88,0,122,0,82,1,125,6,145,4,9,0,245,249,215,251,113,1,200,0,92,0,207,1,187,251,189,251,150,255,121,255,38,0,134,0,175,249,216,240,178,1,83,0,230,0,171,252,178,
1,145,250,70,255,163,252,194,251,167,5,165,2,68,2,80,0,205,2,130,247,105,0,140,1,73,254,96,2,114,4,87,8,144,2,131,253,56,0,24,3,96,5,86,253,183,3,243,2,225,
253,60,0,14,3,199,12,238,3,15,0,211,255,85,0,186,253,176,255,232,1,170,254,156,254,184,8,46,10,178,0,5,0,39,2,189,0,72,1,124,5,121,254,61,2,214,252,53,254,82,
248,187,255,237,255,17,252,14,0,108,255,132,3,69,255,92,0,224,254,23,1,30,254,46,253,222,255,36,2,77,6,114,10,94,1,57,255,204,2,235,5,179,0,61,254,188,251,250,255,157,
0,10,0,76,255,198,0,101,0,232,254,107,252,42,254,83,250,151,255,2,0,197,255,159,0,14,252,77,3,84,255,193,254,29,249,53,0,210,1,146,1,18,0,214,253,6,250,154,245,11,
2,175,0,190,254,160,253,42,0,50,253,75,253,45,0,239,253,36,244,26,240,66,252,147,255,178,255,94,254,89,1,143,252,38,254,54,0,105,4,3,1,82,251,16,255,221,255,164,255,144,
1,209,9,98,254,121,254,57,0,156,4,236,254,249,255,138,1,21,254,83,2,245,1,245,3,232,3,67,1,48,0,12,3,182,5,66,7,79,3,217,0,232,254,127,252,54,255,9,4,197,
4,28,0,192,251,94,252,103,6,77,5,10,0,252,255,243,254,126,252,84,251,43,2,12,0,57,1,178,250,177,3,253,255,225,254,31,254,206,2,102,4,232,249,57,255,243,255,224,2,92,
250,38,251,168,253,22,253,53,1,78,0,70,253,217,247,107,252,248,255,202,0,247,0,45,1,192,3,57,1,236,255,151,6,167,8,18,7,71,2,244,255,101,1,39,0,117,2,209,254,149,
0,11,255,220,2,65,254,166,252,51,255,242,255,132,252,58,253,251,7,149,255,55,0,96,254,79,0,224,252,109,255,99,4,249,255,92,0,42,253,113,253,147,251,224,254,132,254,97,254,179,
251,60,251,46,254,248,255,27,0,74,255,204,250,101,253,218,253,233,1,16,2,153,252,237,252,154,255,242,255,231,255,73,2,93,3,20,0,228,255,208,0,228,1,146,252,68,2,210,255,239,
255,163,0,150,3,242,5,91,255,199,255,112,0,122,4,19,2,102,0,204,1,228,255,155,255,107,255,226,1,78,0,31,1,68,255,73,252,72,254,234,255,102,0,227,255,135,255,68,0,136,
253,11,252,60,0,42,0,207,253,136,254,207,252,161,251,219,255,142,254,250,252,61,251,2,255,144,0,113,255,204,252,2,252,155,3,45,1,218,255,131,255,204,0,43,0,108,255,121,0,2,
1,104,6,49,2,40,0,147,255,221,255,42,0,127,1,72,0,168,254,110,0,14,255,197,255,54,3,48,3,254,1,226,255,194,254,132,0,90,4,212,2,195,255,251,255,211,254,1,1,137,
2,177,255,233,255,52,1,125,0,238,252,96,0,17,0,236,255,141,255,217,252,75,254,58,255,235,255,3,254,215,255,203,255,59,254,244,255,140,0,240,0,124,255,143,0,119,254,242,255,57,
0,135,0,167,255,140,255,160,255,131,0,168,1,197,0,226,255,198,255,252,255,154,0,134,255,128,0,34,1,103,0,232,255,42,0,181,0,80,255,70,0,7,0,67,0,58,2,217,0,92,
0,99,0,59,0,176,255,42,1,177,1,152,255,18,0,88,255,61,0,56,255,251,255,254,255,33,0,43,255,110,253,23,0,112,255,32,0,243,255,238,255,33,255,41,0,204,255,105,0,48,
0,169,0,189,255,33,0,37,0,127,1,86,0,21,255,71,0,252,255,47,0,230,0,12,1,133,254,170,255,32,0,37,0,202,255,191,0,182,0,203,255,69,0,64,0,36,1,2,1,104,
0,35,0,173,255,37,0,253,0,198,0,85,0,42,0,240,255,59,255,9,255,13,0,26,0,84,255,83,255,40,255,33,0,31,0,24,0,44,0,57,255,30,255,224,255,13,0,59,255,163,
255,2,0,79,0,30,0,247,255,108,255,50,0,179,0,220,255,12,0,93,0,84,0,115,255,129,255,7,0,13,0,222,255,207,255,82,0,227,255,4,0,24,0,110,0,113,0,126,0,40,
0,213,255,151,255,225,255,166,0,163,0,12,0,17,0,201,0,112,0,56,0,23,0,13,0,23,0,4,0,232,255,248,255,21,0,67,0,38,0,140,255,180,255,33,0,32,0,247,255,36,
0,14,0,184,255,23,0,244,255,196,255,183,255,222,255,231,255,107,0,82,0,71,0,193,255,250,255,31,0,23,0,137,0,195,0,81,0,247,255,140,0,245,0,98,0,17,0,228,255,42,
0,74,0,109,0,56,0,94,0,62,0,58,0,89,0,127,0,36,0,30,0,44,0,20,0,145,0,20,0,153,0,50,0,71,0,253,255,85,0,108,0,40,0,38,0,218,255,245,255,218,
255,50,0,58,0,23,0,225,255,203,255,7,0,240,255,38,0,56,0,15,0,171,255,167,255,9,0,38,0,215,255,208,255,1,0,248,255,28,0,87,0,66,0,207,255,22,0,11,0,26,
0,225,255,74,0,33,0,229,255,21,0,40,0,100,0,45,0,73,0,20,0,45,0,61,0,64,0,123,0,32,0,14,0,38,0,79,0,61,0,28,0,21,0,11,0,6,0,222,255,227,
255,16,0,4,0,215,255,213,255,248,255,37,0,253,255,246,255,243,255,9,0,230,255,240,255,247,255,252,255,7,0,1,0,247,255,214,255,241,255,194,255,251,255,223,255,222,255,235,255,255,
255,224,255,173,255,222,255,227,255,248,255,7,0,41,0,11,0,217,255,240,255,9,0,11,0,248,255,249,255,235,255,234,255,250,255,242,255,14,0,252,255,231,255,250,255,9,0,247,255,234,
255,233,255,224,255,215,255,229,255,232,255,243,255,234,255,248,255,215,255,236,255,254,255,237,255,225,255,205,255,241,255,235,255,243,255,238,255,235,255,239,255,224,255,238,255,239,255,243,255,241,
255,241,255,218,255,229,255,240,255,245,255,242,255,243,255,238,255,242,255,244,255,251,255,12,0,244,255,249,255,248,255,251,255,4,0,249,255,250,255,252,255,254,255,254,255,252,255,247,255,247,
255,251,255,248,255,238,255,243,255,248,255,250,255,249,255,253,255,0,0,248,255,250,255,252,255,253,255,245,255,250,255,245,255,245,255,244,255,242,255,242,255,243,255,243,255,243,255,243,255,245,
255,245,255,245,255,244,255,243,255,243,255,243,255,242,255,240,255,239,255,238,255,236,255,236,255,235,255,234,255,233,255,234,255,236,255,238,255,237,255,237,255,237,255,237,255,237,255,237,255,235,
255,235,255,235,255,234,255,232,255,232,255,232,255,233,255,233,255,233,255,234,255,235,255,235,255,235,255,235,255,235,255,234,255,234,255,235,255,235,255,234,255,236,255,236,255,236,255,236,255,237,
255,238,255,239,255,239,255,238,255,239,255,240,255,240,255,240,255,238,255,237,255,237,255,239,255,239,255,240,255,240,255,240,255,241,255,241,255,241,255,241,255,241,255,242,255,242,255,240,255,240,
255,240,255,240,255,240,255,240,255,241,255,240,255,242,255,242,255,243,255,244,255,244,255,243,255,242,255,242,255,241,255,241,255,240,255,241,255,243,255,243,255,244,255,244,255,244,255,244,255,243,
255,242,255,241,255,242,255,241,255,242,255,243,255,243,255,242,255,242,255,243,255,244,255,244,255,244,255,244,255,243,255,242,255,242,255,242,255,243,255,244,255,245,255,245,255,244,255,244,255,244,
255,244,255,244,255,244,255,244,255,244,255,245,255,244,255,244,255,245,255,244,255,244,255,244,255,243,255,242,255,242,255,243,255,244,255,245,255,246,255,246,255,248,255,249,255,250,255,251,255,251,
255,251,255,252,255,252,255,252,255,253,255,252,255,252,255,252,255,251,255,252,255,251,255,252,255,253,255,253,255,255,255,1,0,2,0,2,0,2,0,2,0,2,0,2,0,4,0,5,0,5,
0,5,0,5,0,5,0,5,0,6,0,7,0,9,0,10,0,12,0,14,0,14,0,15,0,15,0,14,0,13,0,13,0,12,0,12,0,12,0,11,0,11,0,11,0,11,0,11,0,12,
0,14,0,15,0,17,0,18,0,18,0,18,0,17,0,16,0,15,0,15,0,15,0,15,0,14,0,14,0,14,0,15,0,15,0,16,0,16,0,16,0,16,0,16,0,16,0,15,0,14,
0,13,0,12,0,11,0,10,0,9,0,9,0,8,0,8,0,9,0,9,0,10,0,11,0,11,0,12,0,13,0,12,0,12,0,13,0,12,0,11,0,11,0,10,0,10,0,9,0,9,
0,8,0,7,0,7,0,7,0,7,0,6,0,6,0,6,0,6,0,6,0,5,0,4,0,5,0,4,0,4,0,4,0,3,0,3,0,2,0,2,0,1,0,2,0,2,0,2,0,3,
0,3,0,3,0,3,0,2,0,2,0,2,0,1,0,0,0,255,255,254,255,253,255,252,255,252,255,252,255,252,255,252,255,253,255,253,255,252,255,253,255,253,255,253,255,253,255,253,255,252,
255,252,255,251,255,251,255,251,255,250,255,250,255,250,255,251,255,251,255,252,255,252,255,252,255,252,255,252,255,251,255,251,255,251,255,251,255,251,255,251,255,252,255,252,255,252,255,252,255,251,
255,251,255,251,255,251,255,252,255,253,255,254,255,254,255,255,255,255,255,255,255,0,0,255,255,255,255,255,255,0,0,255,255,255,255,254,255,255,255,255,255,255,255,0,0,1,0,1,0,2,
0,1,0,1,0,1,0,1,0,1,0,2,0,3,0,3,0,3,0,3,0,3,0,3,0,3,0,3,0,3,0,4,0,4,0,4,0,4,0,5,0,5,0,4,0,3,0,3,0,3,
0,3,0,3,0,3,0,3,0,3,0,3,0,2,0,2,0,2,0,2,0,1,0,1,0,255,255,254,255,254,255,253,255,253,255,252,255,252,255,252,255,252,255,252,255,252,255,252,255,251,
255,251,255,251,255,251,255,251,255,251,255,250,255,250,255,251,255,251,255,250,255,250,255,249,255,248,255,248,255,248,255,248,255,248,255,248,255,248,255,248,255,249,255,249,255,249,255,249,255,249,
255,249,255,249,255,249,255,249,255,250,255,250,255,251,255,251,255,251,255,251,255,252,255,252,255,252,255,252,255,252,255,251,255,251,255,251,255,251,255,251,255,251,255,251,255,252,255,252,255,252,
255,252,255,252,255,252,255,252,255,253,255,253,255,253,255,253,255,254,255,254,255,254,255,254,255,255,255,255,255,255,255,255,255,255,255,0,0,0,0,1,0,1,0,1,0,0,0,1,0,1,
0,2,0,2,0,2,0,1,0,1,0,1,0,1,0,1,0,1,0,1,0,1,0,1,0,1,0,1,0,1,0,1,0,1,0,1,0,1,0,1,0,0,0,255,255,255,255,255,255,255,
255,255,255,255,255,255,255,255,255,255,255,0,0,255,255,255,255,255,255,255,255,255,255,255,255,254,255,254,255,254,255,254,255,254,255,254,255,254,255,254,255,254,255,254,255,254,255,254,255,254,
255,253,255,254,255,254,255,253,255,254,255,254,255,253,255,254,255,254,255,254,255,253,255,253,255,253,255,253,255,253,255,254,255,254,255,254,255,254,255,254,255,254,255,254,255,254,255,254,255,254,
255,254,255,254,255,254,255,254,255,254,255,254,255,254,255,254,255,254,255,254,255,254,255,254,255,254,255,254,255,254,255,254,255,254,255,255,255,255,255,255,255,255,255,255,255,255,255,255,255,255,
255,255,255,255,255,255,255,255,255,255,255,255,255,255,255,255,255,255,255,255,255,255,255,255,255,255,255,255,255,255,255,255,255,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,
0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,76,73,83,84,68,0,0,0,73,78,70,79,73,67,82,68,12,0,0,
0,49,57,57,56,45,48,56,45,50,52,0,0,73,83,70,84,36,0,0,0,83,111,117,110,100,32,70,111,114,103,101,32,52,46,48,32,40,108,105,98,115,110,100,102,105,108,101,45,49,
46,48,46,51,49,41,0,105,100,51,32,66,0,0,0,73,68,51,3,0,0,0,0,0,56,84,88,88,88,0,0,0,25,0,0,0,83,111,102,116,119,97,114,101,0,83,111,117,110,100,
32,70,111,114,103,101,32,52,46,48,84,68,82,67,0,0,0,11,0,0,0,49,57,57,56,45,48,56,45,50,52,};
			return mdzoom_bytes;
		}
        public static byte[] GetMDFireAudioAsBytes()
            {
				byte[] mdfire_bytes = {
                82,73,70,70,62,142,1,0,87,65,86,69,102,109,116,32,16,0,0,0,1,0,1,0,34,86,0,0,68,172,0,0,2,0,16,0,80,65,68,32,204,15,0,0,0,0,0,0,0,
0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,
0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,
0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,
0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,
0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,
0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,
0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,
0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,
0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,
0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,
0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,
0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,
0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,
0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,
0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,
0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,
0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,
0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,
0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,
0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,
0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,
0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,
0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,
0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,
0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,
0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,
0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,
0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,
0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,
0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,
0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,
0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,
0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,
0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,
0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,
0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,
0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,
0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,
0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,
0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,
0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,
0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,
0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,
0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,
0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,
0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,
0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,
0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,
0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,
0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,
0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,
0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,
0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,
0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,
0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,
0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,
0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,
0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,
0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,
0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,
0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,
0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,
0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,
0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,
0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,
0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,
0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,
0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,
0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,
0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,
0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,
0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,
0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,
0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,
0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,
0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,
0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,
0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,
0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,
0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,
0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,0,100,97,116,97,0,126,1,0,153,253,14,
254,42,254,128,253,255,251,133,250,117,247,171,248,232,251,240,251,190,252,162,255,232,4,237,7,227,5,211,0,189,252,131,252,239,253,40,0,118,2,97,1,152,252,243,250,53,250,89,249,184,
246,98,246,66,247,163,245,240,241,133,238,118,234,39,236,171,241,85,243,228,245,64,251,255,250,116,249,137,249,40,251,45,248,153,243,124,245,87,250,91,255,97,254,59,0,236,1,63,6,218,
3,7,20,217,233,10,230,73,237,111,238,21,240,61,236,203,233,120,232,233,233,195,233,161,234,228,236,156,237,14,241,90,246,76,250,140,248,177,245,87,245,250,247,252,248,73,248,157,242,28,
242,135,246,235,254,134,1,190,3,136,0,255,0,240,254,94,2,242,249,111,222,208,225,158,229,22,234,113,221,177,214,101,228,119,244,115,239,114,227,252,220,48,203,212,215,48,227,107,212,98,
213,50,220,2,240,213,242,182,245,153,253,156,6,50,246,148,12,189,12,174,8,82,251,151,244,14,245,188,253,207,20,172,25,121,25,235,15,78,247,242,243,223,254,2,242,164,242,232,20,174,
255,150,25,234,252,5,1,250,244,218,2,183,254,204,1,230,4,0,2,63,13,142,27,115,1,17,11,64,7,78,239,156,21,188,19,173,21,85,19,92,21,39,19,109,18,159,21,196,17,2,
30,137,37,120,44,122,24,60,12,184,18,163,42,242,44,65,18,86,8,252,16,121,33,2,30,199,37,239,3,76,7,94,31,13,20,97,4,93,254,184,13,123,1,91,239,221,5,194,4,111,
239,172,2,31,1,35,6,115,11,40,17,220,13,159,8,199,253,222,248,215,1,119,14,138,254,106,244,233,9,192,6,90,245,12,230,0,250,240,242,107,253,98,255,146,5,37,6,250,18,234,
27,129,32,68,33,218,11,165,14,199,11,147,252,149,0,135,14,183,17,153,42,17,49,231,61,6,44,117,3,111,244,95,243,27,254,139,29,136,18,226,1,255,254,1,9,59,252,208,12,46,
27,85,11,238,3,173,7,8,16,51,22,227,19,29,17,67,11,40,22,207,36,82,22,91,3,51,236,146,234,25,234,179,237,166,241,157,247,123,243,1,3,8,26,35,239,138,239,138,239,29,
241,242,235,240,230,45,233,245,234,208,235,96,229,143,220,120,214,143,210,196,224,43,239,108,237,13,246,33,1,22,2,194,251,237,237,229,227,189,230,127,232,188,233,254,235,66,241,99,229,241,
220,235,220,26,238,64,245,108,243,57,245,29,254,35,247,107,240,198,253,251,14,76,28,155,17,143,255,70,0,76,0,97,232,82,213,8,220,232,222,8,223,151,217,247,217,224,217,118,217,13,
201,196,197,58,206,13,252,199,9,132,4,145,12,204,1,130,8,133,244,23,212,7,220,106,225,200,225,108,224,137,228,85,237,91,249,29,11,133,0,207,241,205,252,24,243,174,234,106,224,144,
220,238,224,78,231,186,235,92,214,61,209,131,209,242,209,236,214,186,215,177,217,46,218,163,216,173,210,12,218,96,213,253,221,112,230,101,223,60,204,52,195,78,216,82,5,12,233,73,217,189,
251,234,1,97,251,204,232,83,224,90,244,143,238,74,222,168,227,53,235,69,248,190,235,166,219,156,216,185,214,41,217,130,216,132,215,143,216,52,216,166,218,127,213,127,215,196,213,97,214,29,
223,174,226,199,221,176,215,85,210,29,210,172,213,74,233,177,19,61,19,217,234,177,233,35,242,244,242,228,242,223,242,152,241,161,241,223,243,235,220,231,222,38,234,71,221,42,223,231,228,155,
224,141,225,226,224,181,226,75,214,90,207,187,207,138,214,47,222,177,223,227,222,134,220,252,225,93,226,145,239,41,242,251,1,75,13,234,6,14,13,71,14,218,24,241,26,228,26,21,26,148,
9,57,241,51,239,111,244,131,247,184,242,96,238,176,239,245,11,167,21,197,252,128,253,207,250,89,255,96,254,64,242,112,242,184,234,191,233,210,236,200,242,236,239,252,243,210,4,228,19,0,
29,191,42,122,49,28,49,117,56,28,48,113,47,231,61,97,57,245,38,177,44,173,31,83,24,14,16,160,3,239,6,147,14,73,1,20,250,187,253,232,1,207,0,76,1,20,4,161,5,234,
8,147,19,202,7,1,239,166,243,92,242,151,236,249,229,69,231,44,240,44,246,203,254,254,6,174,9,196,16,157,19,24,15,171,7,47,9,234,10,230,6,84,5,19,11,229,13,114,14,74,
7,219,253,230,3,180,5,22,7,111,4,239,2,104,12,162,10,196,8,131,18,207,16,249,249,134,246,91,253,67,4,123,9,35,8,112,2,31,23,130,49,140,37,181,14,60,255,253,12,20,
45,31,55,204,48,174,48,246,60,162,51,161,45,138,56,212,48,252,49,194,38,99,33,96,25,27,20,59,31,152,26,142,29,115,11,135,251,199,243,48,236,133,244,100,2,162,9,19,4,32,
255,238,242,113,233,37,235,66,235,130,241,11,255,196,255,162,248,183,248,14,251,108,245,64,247,49,250,210,253,166,253,48,245,239,232,46,229,228,238,204,246,35,241,38,235,162,227,67,223,78,
219,179,225,233,241,223,246,35,252,20,234,123,209,29,210,40,226,207,241,253,247,81,253,209,250,136,238,31,231,244,219,131,221,96,228,159,229,250,232,225,228,61,240,222,2,40,246,6,243,188,
239,198,235,152,238,14,242,197,235,216,212,184,217,205,227,120,228,18,217,25,210,121,222,231,241,252,11,16,29,73,32,38,29,5,35,40,34,254,41,233,31,10,15,129,19,65,37,218,52,115,
51,84,35,133,20,12,18,221,16,210,13,95,12,232,13,218,11,172,14,51,11,30,1,68,251,233,244,113,245,254,249,64,255,72,250,245,240,209,238,229,243,175,247,62,255,16,254,153,253,179,
254,190,7,102,12,222,9,191,0,118,253,167,2,220,28,168,51,183,49,77,22,228,4,210,252,102,252,134,248,251,253,5,11,104,14,142,12,157,13,117,20,222,26,205,20,50,12,83,3,206,
254,201,252,144,8,217,11,98,2,88,255,142,3,223,255,119,2,229,254,120,6,80,6,223,14,241,13,214,12,117,37,54,49,5,49,54,38,103,26,112,38,110,52,231,61,231,61,231,61,33,
50,160,37,97,45,250,55,157,60,74,45,47,24,104,10,95,18,66,28,13,32,148,30,144,15,115,253,1,1,155,8,169,6,90,3,136,248,195,242,104,250,130,9,188,16,172,12,164,5,146,
6,10,16,60,12,106,242,155,229,41,225,204,227,203,232,47,233,225,222,147,214,53,219,135,231,81,242,138,253,241,0,230,245,14,235,188,231,177,240,150,249,43,253,72,255,78,1,53,250,236,
241,26,237,222,236,222,241,13,244,186,243,69,241,141,241,107,249,192,6,242,10,101,11,186,20,192,39,133,48,19,44,206,28,76,12,196,1,204,3,122,8,27,6,197,3,177,12,11,18,159,
11,239,249,13,244,227,255,244,10,248,26,124,29,88,16,51,8,243,2,199,5,106,9,104,17,146,26,238,26,17,23,144,13,188,0,112,4,2,16,210,17,247,7,253,2,18,10,144,10,30,
19,26,27,175,55,203,59,10,56,250,57,141,56,212,50,192,40,132,33,248,27,104,24,218,26,1,32,160,34,243,33,229,39,138,40,182,36,110,34,99,20,67,7,57,254,78,0,177,8,8,
13,143,3,133,254,184,4,149,3,160,244,187,243,154,254,127,13,150,13,182,11,19,13,69,16,231,29,185,49,35,41,175,31,5,32,45,24,36,14,168,3,203,247,174,248,16,2,93,250,69,
249,40,14,157,32,180,40,86,37,16,32,31,20,122,20,32,23,63,17,249,19,104,20,170,18,251,15,19,21,254,27,140,20,247,21,195,23,158,26,140,33,224,32,171,34,155,37,141,46,227,
37,156,27,34,35,192,44,28,55,103,54,125,51,132,50,49,48,252,33,92,23,12,19,19,13,213,5,80,248,110,237,68,235,106,226,103,234,61,253,228,7,6,9,209,2,234,4,229,14,181,
30,56,44,35,49,0,37,15,28,207,23,18,9,42,255,250,254,212,2,237,12,165,26,211,29,229,23,243,13,37,4,42,6,44,4,88,254,35,241,199,236,211,241,6,251,32,246,124,238,127,
234,4,241,8,250,131,1,111,248,220,226,135,215,194,216,162,233,1,244,81,255,13,6,220,5,32,7,76,1,190,242,179,232,244,241,1,4,242,13,137,20,242,30,4,39,213,43,97,35,173,
26,224,20,29,20,80,18,68,24,44,17,250,5,78,243,31,243,96,252,150,6,96,17,86,28,147,39,236,27,133,11,250,13,94,11,43,2,222,255,61,248,155,243,55,239,245,229,177,225,104,
225,39,222,203,216,3,222,74,228,173,236,229,237,205,237,191,240,85,233,6,235,252,233,5,226,182,232,201,235,164,230,119,222,144,216,165,227,193,238,90,247,15,245,2,231,34,228,44,234,85,
239,135,240,186,240,100,251,149,4,62,24,149,33,240,22,114,17,165,26,20,27,104,19,13,5,255,16,190,41,231,46,57,51,243,40,135,25,25,13,82,1,71,3,0,3,168,255,244,254,109,
251,200,9,105,11,221,7,212,22,175,31,47,45,110,52,167,39,131,37,183,35,24,30,87,20,124,20,151,25,100,31,54,30,193,22,60,22,244,27,222,29,42,26,188,13,233,2,92,6,123,
15,152,9,93,2,180,247,169,232,86,233,154,241,173,242,194,243,158,252,140,6,29,16,195,5,252,3,138,21,84,28,155,31,54,37,55,45,191,52,200,55,235,43,131,41,113,53,140,53,18,
55,251,59,99,56,226,52,156,49,224,41,50,40,148,34,65,33,119,28,111,20,212,32,241,46,219,51,231,61,231,61,193,44,128,29,74,14,255,8,181,8,143,11,135,5,11,1,25,3,125,
2,114,252,101,1,2,15,114,24,104,29,157,40,111,46,225,53,208,55,16,50,17,36,135,33,41,34,111,38,188,39,86,40,92,44,133,56,124,55,249,52,47,53,188,48,51,50,170,48,145,
39,100,29,172,32,193,23,75,16,116,13,157,10,113,16,111,22,216,18,44,10,28,1,46,2,171,5,29,11,112,17,226,15,62,5,200,4,170,8,91,12,241,8,208,251,168,248,185,249,68,
7,74,25,160,22,146,10,133,254,145,254,197,7,38,14,182,4,198,247,246,239,124,243,3,247,109,253,174,245,165,232,243,221,16,218,27,219,202,225,220,228,72,224,122,213,162,214,114,226,193,
229,91,225,246,228,96,232,208,239,116,249,102,3,244,2,197,253,207,2,58,3,16,11,154,31,134,45,241,39,221,25,122,9,150,3,234,253,196,240,160,234,100,220,232,214,61,215,128,218,45,
217,251,217,145,219,228,219,172,218,238,222,119,213,63,216,205,229,89,229,240,222,202,222,213,230,66,241,253,244,201,4,60,19,87,28,169,29,6,31,125,33,199,27,103,33,127,32,200,27,150,
15,76,0,167,245,51,230,3,224,56,218,169,226,206,232,191,242,61,241,109,232,211,234,146,232,120,238,171,241,108,233,212,212,132,206,52,206,149,218,98,230,22,247,250,2,139,0,101,2,65,
17,252,27,230,16,177,15,15,19,113,27,118,23,203,9,100,2,115,3,240,1,6,6,200,253,128,236,108,236,2,251,30,6,23,9,28,10,14,14,139,8,221,1,56,4,6,2,90,5,113,
8,10,253,192,244,162,240,121,249,174,248,177,245,56,243,20,241,96,242,29,237,224,230,22,234,75,236,187,229,150,227,31,229,114,241,144,254,194,240,60,225,182,222,61,240,117,5,55,10,198,
4,169,13,168,15,128,11,80,243,208,221,132,227,198,239,104,243,113,240,78,233,66,233,253,242,148,0,226,3,36,4,154,253,169,234,186,226,74,242,55,9,32,18,77,14,108,10,254,16,146,
27,153,30,219,18,77,9,232,251,122,4,237,20,251,15,234,6,9,10,186,11,155,17,99,15,16,14,174,20,19,24,244,33,94,54,7,61,157,51,225,29,177,20,47,22,217,28,79,33,156,
33,185,28,26,31,108,35,33,32,105,13,132,255,150,253,82,255,148,5,148,7,43,15,67,22,158,29,153,35,234,35,145,36,138,26,207,16,220,8,203,3,226,249,235,230,75,222,205,223,142,
227,22,231,148,233,171,235,225,238,173,239,142,236,167,241,66,2,89,11,78,6,2,3,207,7,112,13,99,17,200,18,60,7,197,0,120,254,232,2,5,10,196,254,64,235,151,223,177,219,208,
227,206,235,16,236,134,233,216,230,56,232,41,238,108,233,114,225,149,220,181,223,140,234,242,244,92,249,122,249,166,251,176,254,60,252,17,249,209,246,173,247,128,244,224,236,215,219,98,201,248,
197,134,196,205,199,237,196,25,194,140,195,85,198,56,206,170,206,81,201,198,197,25,194,254,200,171,203,255,196,20,200,190,196,104,200,153,200,171,198,116,204,108,216,64,219,235,222,255,229,34,
243,114,1,1,254,249,251,176,252,49,254,194,252,84,243,200,233,132,227,218,227,127,228,131,224,52,218,35,210,138,204,54,209,121,217,95,219,231,212,247,207,37,218,181,240,215,249,3,0,156,
253,20,247,3,252,206,247,207,247,130,248,227,246,56,253,22,5,164,7,234,4,154,252,141,248,225,238,57,231,13,230,11,227,136,234,62,242,112,246,187,244,112,239,54,245,9,245,93,239,95,
229,105,221,114,213,252,222,254,230,246,230,209,225,172,213,211,206,247,200,30,199,101,202,127,200,140,199,123,209,35,218,231,218,112,217,190,227,150,238,136,234,120,230,103,224,127,219,224,219,37,
220,131,218,224,213,230,212,228,214,201,219,25,227,232,230,19,238,251,243,199,243,36,241,94,235,135,233,97,233,116,229,201,229,230,230,254,238,48,239,137,232,60,231,7,225,124,215,99,216,133,
213,217,210,53,197,25,194,25,194,25,194,116,199,224,201,201,207,87,209,24,216,251,215,207,208,253,203,135,211,177,221,160,231,108,239,11,245,148,251,215,1,7,8,101,17,170,25,156,24,123,
21,235,15,102,17,216,15,149,9,70,3,125,251,190,250,78,253,17,3,85,9,22,14,63,16,182,11,152,3,131,1,147,5,111,11,56,8,50,11,255,20,19,17,85,15,35,14,115,15,101,
7,73,252,130,250,3,6,253,11,213,16,29,17,151,25,116,28,61,26,135,23,93,27,162,23,113,21,193,16,107,9,90,253,171,233,250,233,146,252,189,13,117,12,43,3,116,3,225,10,174,
20,187,21,102,20,77,23,57,20,193,12,0,2,188,254,175,1,2,2,239,253,79,249,78,240,25,238,107,243,104,255,50,255,193,241,214,240,136,246,20,2,83,7,50,11,240,8,100,17,109,
23,222,30,70,34,28,26,239,29,29,23,151,19,237,20,162,17,65,24,133,18,36,17,230,20,106,12,246,254,190,244,163,4,117,12,159,1,30,235,4,225,60,218,40,222,171,229,122,231,168,
226,124,219,235,219,211,228,160,228,238,215,104,209,159,210,136,216,87,216,90,216,163,219,128,222,20,221,90,215,176,209,173,213,191,210,78,206,71,211,187,206,10,209,40,213,237,232,123,251,138,
247,142,246,162,251,234,244,97,233,131,222,156,215,196,221,86,232,109,240,184,246,0,252,239,248,203,253,177,3,238,11,16,27,102,41,14,58,213,59,138,49,158,42,52,41,198,46,244,47,230,
50,243,48,22,46,33,47,230,51,58,49,92,36,209,15,32,0,193,248,161,245,176,250,120,252,153,5,10,23,15,28,96,28,8,28,225,32,81,43,243,50,162,53,238,58,245,59,9,60,116,
53,10,47,19,46,51,42,66,40,156,44,153,45,177,35,186,31,118,41,184,39,202,27,147,11,34,253,197,245,157,246,107,253,136,254,49,248,49,246,230,246,13,254,54,3,117,11,19,18,72,
23,103,31,76,31,188,18,213,11,172,16,217,23,200,20,181,4,192,247,76,247,195,246,218,253,202,249,191,241,88,239,250,240,235,241,205,237,148,238,96,253,83,16,171,28,253,27,196,18,74,
13,113,7,111,10,87,8,129,1,228,253,37,4,156,13,242,12,251,10,69,12,198,14,60,11,180,9,45,12,201,6,167,1,162,2,200,14,110,16,180,254,177,233,246,220,89,213,148,209,26,
210,186,212,167,216,77,224,88,236,37,239,125,230,62,208,147,202,27,219,105,233,135,235,19,238,47,239,36,251,170,5,22,251,116,243,237,240,13,245,67,238,57,228,195,227,247,232,171,231,95,
236,232,249,251,254,28,254,120,245,45,239,84,235,77,229,46,226,103,231,131,239,67,244,5,243,122,240,53,236,164,240,156,246,90,240,73,234,97,219,144,203,38,196,242,200,106,210,247,221,196,
224,222,231,48,242,97,251,58,2,134,1,143,3,94,2,70,252,110,242,193,254,113,12,148,18,118,33,244,45,15,39,81,26,84,19,44,13,60,6,223,0,197,245,103,244,105,254,47,15,86,
17,162,1,199,249,117,1,107,11,117,21,0,15,37,254,169,0,226,255,62,7,143,15,56,22,225,28,236,30,244,38,100,52,107,45,97,32,91,12,136,255,149,0,183,6,36,11,81,10,179,
12,25,18,74,31,56,45,30,39,242,27,105,17,206,13,4,15,53,18,121,16,242,9,188,254,143,242,38,238,1,232,122,221,205,220,203,233,46,239,114,229,81,217,22,208,227,218,190,242,202,
251,62,247,82,246,53,252,96,253,67,251,85,249,7,245,35,246,236,244,19,3,154,11,176,7,226,255,168,249,89,241,12,244,80,248,184,243,28,229,21,222,134,226,253,229,253,221,77,211,146,
200,134,196,62,206,92,231,72,241,36,241,64,229,118,227,25,234,192,236,58,242,231,240,9,244,49,240,233,235,115,234,46,228,233,234,97,237,240,244,76,240,19,230,29,232,157,235,255,248,87,
252,188,248,240,236,65,232,78,239,95,247,239,245,111,249,221,252,49,0,109,245,69,238,9,235,2,238,77,240,14,233,126,219,82,210,181,219,247,236,41,250,55,0,145,4,206,14,51,20,151,
17,244,14,227,15,85,17,5,15,84,13,10,19,250,29,181,36,94,48,129,58,97,61,119,54,32,42,10,31,84,26,151,31,179,40,201,35,97,31,41,40,57,43,230,42,223,37,31,33,41,
25,32,14,180,14,23,28,60,36,54,27,143,14,70,13,152,22,231,37,118,40,87,41,132,42,88,40,83,34,225,30,113,20,126,23,173,28,91,38,123,47,202,53,234,43,182,26,188,15,176,
19,90,15,116,5,140,6,67,18,44,27,25,34,68,40,45,38,22,37,172,38,111,43,50,43,71,42,54,45,132,50,165,56,63,59,12,58,12,56,46,57,40,61,107,53,78,49,26,39,234,
29,242,22,66,15,37,1,22,251,8,9,119,30,144,44,113,39,182,22,129,19,107,21,63,24,19,28,217,16,82,10,112,15,149,26,201,35,72,31,206,15,244,5,129,16,100,28,114,21,179,
250,126,245,56,6,89,21,248,26,86,24,243,12,78,7,83,10,206,15,226,10,56,255,167,249,54,248,18,250,80,254,75,239,135,220,14,216,140,229,130,245,248,249,158,236,251,228,71,232,106,
235,80,229,71,209,64,200,226,203,64,222,189,237,1,245,240,9,96,11,69,13,118,18,67,5,213,255,94,247,218,245,131,252,238,5,151,11,60,16,85,29,78,39,137,37,221,33,127,26,191,
32,186,32,152,18,42,253,175,245,36,4,46,19,186,15,99,5,201,5,166,23,177,25,29,14,243,4,54,254,176,255,2,4,148,5,133,1,186,252,167,246,50,253,24,6,84,16,65,17,50,
11,217,2,66,251,4,252,6,2,23,250,93,231,161,225,52,235,13,247,129,251,217,1,192,9,243,17,253,22,246,18,58,6,143,251,2,2,166,8,135,20,180,25,36,29,17,26,253,17,101,
12,203,2,209,251,123,250,92,240,19,220,99,209,123,208,148,207,8,205,124,202,204,217,30,229,59,238,240,239,22,228,124,215,74,217,216,225,145,232,181,215,54,202,158,205,158,214,134,221,238,
225,245,227,168,237,17,239,189,240,60,248,89,234,231,222,63,213,198,219,78,226,87,219,158,208,205,203,223,209,8,234,199,245,25,240,252,222,175,221,250,236,244,248,130,253,192,250,65,7,105,
21,160,28,0,24,43,22,52,26,110,17,61,1,130,245,10,248,153,4,223,7,66,248,165,233,141,238,194,255,90,9,159,5,111,253,91,255,1,6,2,4,69,254,95,252,226,2,166,14,245,
23,9,16,19,2,191,250,55,253,130,252,130,2,32,6,33,0,209,246,11,237,252,238,77,252,45,10,237,12,24,11,91,8,228,16,86,24,89,28,148,25,219,27,134,34,2,43,156,48,46,
55,99,54,33,57,60,51,25,54,210,55,118,60,24,57,156,45,23,34,96,33,136,35,172,31,23,26,223,24,70,30,221,36,217,37,66,20,75,1,135,244,243,253,115,8,40,11,174,7,95,
0,246,4,30,8,20,2,157,251,110,249,50,7,151,20,130,21,14,3,139,243,124,249,121,19,92,33,79,35,253,33,92,45,72,44,131,30,243,25,146,30,229,42,234,41,185,39,219,32,28,
26,35,17,98,8,191,5,238,15,220,18,61,15,59,7,96,255,81,3,119,3,246,255,54,0,83,3,224,13,156,19,140,15,34,252,185,232,138,227,159,219,58,204,109,194,252,210,127,236,68,
251,88,253,246,248,206,250,143,252,159,249,11,251,81,245,67,236,245,237,54,254,145,3,202,249,144,245,139,247,9,1,112,2,98,254,125,240,37,234,253,230,160,239,109,244,121,252,50,255,221,
251,214,248,119,1,66,8,153,251,129,232,123,224,170,228,213,230,19,246,226,248,180,227,47,215,138,218,218,233,92,241,62,237,66,228,31,216,143,206,192,206,33,219,27,217,196,220,144,229,173,
236,145,250,70,252,158,242,16,237,138,230,182,224,117,211,49,209,182,213,209,215,243,206,188,197,32,212,119,226,13,228,130,235,71,232,100,213,241,205,94,206,34,215,215,232,164,244,9,248,155,
244,183,250,219,254,145,244,110,235,219,219,224,200,26,194,184,205,163,223,78,226,26,221,37,228,117,234,20,235,127,227,158,219,252,212,29,206,128,210,83,220,13,235,206,246,38,248,209,252,190,
0,88,5,86,8,233,12,96,8,9,244,194,223,209,219,247,223,190,231,82,222,43,207,71,200,173,203,255,221,193,230,5,222,223,207,25,194,165,196,40,217,41,230,100,234,114,228,236,217,241,
216,215,228,220,245,10,234,52,214,239,220,15,250,96,12,197,3,229,247,168,234,38,249,196,10,199,11,38,5,203,248,72,244,235,249,16,253,93,9,210,15,120,15,202,1,136,242,245,235,59,
229,221,220,82,220,208,238,196,248,18,252,90,241,45,247,226,253,245,253,197,250,167,243,184,231,39,221,126,231,129,235,124,238,17,250,210,2,241,13,254,25,68,29,114,21,55,17,173,10,96,
1,252,246,232,1,253,22,33,31,137,15,59,254,135,254,89,253,214,2,145,0,172,243,167,228,1,216,191,216,119,225,113,247,163,253,120,234,121,225,167,233,82,249,128,5,37,254,84,237,81,
233,90,2,150,28,128,24,154,0,65,246,113,8,226,13,131,6,109,255,46,242,8,239,61,242,123,240,73,235,167,239,239,233,50,229,173,230,221,236,88,236,3,226,48,216,212,210,179,213,13,
215,73,215,161,224,61,237,231,245,73,234,206,216,91,215,10,219,208,226,22,222,175,201,25,194,25,194,25,194,24,194,208,194,66,199,239,200,119,196,157,198,97,201,133,205,255,204,229,202,85,
218,153,228,95,240,39,233,10,216,69,212,19,200,25,194,142,197,131,222,146,228,78,220,83,209,145,200,49,194,125,194,25,194,25,194,25,194,210,200,139,216,99,221,252,221,54,216,82,211,5,
218,89,223,105,218,126,208,228,199,20,206,237,206,80,220,75,240,17,248,200,232,122,215,160,214,231,218,139,219,121,215,12,223,239,245,48,10,195,16,236,7,77,252,186,253,62,5,169,5,0,
10,241,2,177,248,187,250,37,254,129,6,245,8,103,15,167,7,155,6,11,24,37,28,75,23,245,5,105,241,111,251,54,23,124,37,43,44,29,29,110,23,175,26,224,30,109,12,129,247,7,
248,239,7,106,26,172,34,75,27,7,20,163,8,161,254,118,255,231,10,180,18,115,16,83,24,224,28,11,23,200,30,157,36,238,35,58,32,222,39,122,50,80,52,148,48,2,46,216,41,10,
40,121,43,120,47,31,43,52,31,15,17,192,3,239,249,106,6,155,10,91,11,72,250,75,248,109,19,226,35,95,24,210,254,80,233,173,236,135,241,82,2,174,7,205,10,141,13,220,19,51,
20,144,6,204,3,248,10,149,6,157,246,74,231,194,218,60,226,195,235,97,250,60,1,178,254,11,254,155,235,6,223,119,224,55,228,28,236,227,236,69,233,219,232,206,239,218,241,237,225,48,
215,155,218,157,235,168,236,186,224,130,218,24,234,201,3,15,5,186,249,66,241,134,249,48,1,236,2,250,254,235,4,115,8,147,3,190,249,226,252,135,4,187,0,84,241,61,225,90,219,248,
213,132,216,132,220,168,230,70,244,224,250,4,251,193,246,31,239,184,238,94,234,159,246,29,13,132,30,189,43,178,57,191,58,206,47,86,50,3,47,94,31,106,27,26,28,7,26,216,19,214,
11,119,6,185,10,191,17,89,17,238,25,221,37,144,33,233,26,181,20,146,17,2,29,155,43,183,44,80,41,201,33,77,21,225,4,239,251,23,248,200,235,27,239,0,249,30,242,169,224,9,
208,178,208,112,211,30,215,186,220,138,222,156,228,161,240,83,4,110,27,193,27,56,24,209,20,210,13,220,18,86,31,125,31,253,23,62,16,146,24,199,32,227,41,125,39,130,33,133,33,151,
34,7,48,5,58,200,54,128,50,65,48,231,61,231,61,231,61,200,55,100,41,165,37,185,39,190,35,114,20,163,11,98,19,17,36,123,36,35,27,2,22,240,31,55,36,215,23,83,13,113,
2,45,7,0,7,58,4,204,11,237,9,57,3,52,252,176,242,235,234,200,231,35,239,85,236,149,229,116,233,191,244,41,255,170,0,209,3,194,3,45,0,81,3,184,4,192,0,28,5,93,
15,27,32,158,33,246,29,19,18,102,2,219,248,200,255,118,14,227,22,104,15,121,12,194,16,250,27,57,21,99,11,30,9,100,2,178,16,246,31,161,34,156,30,11,23,242,27,69,40,26,
33,185,26,177,19,85,13,76,12,24,12,17,13,4,20,227,23,184,27,219,22,78,18,94,17,115,32,6,47,0,37,246,26,239,33,74,48,8,57,240,51,132,50,29,55,134,58,162,55,254,
56,164,51,244,36,233,34,189,41,160,55,31,54,67,42,184,37,78,43,224,55,76,57,52,40,146,33,59,39,131,43,249,41,175,33,15,22,153,14,211,15,118,23,116,21,27,14,195,12,204,
7,33,10,48,19,171,18,217,252,98,241,247,252,186,9,35,3,209,2,152,8,106,14,46,19,246,14,158,18,173,22,187,29,119,39,91,51,245,53,11,50,93,47,14,41,254,32,31,31,13,
44,66,52,30,49,92,46,167,45,230,48,129,50,104,54,238,53,131,45,206,49,81,50,165,50,249,37,58,34,214,29,142,14,94,21,237,42,230,47,48,29,109,10,169,2,255,12,73,19,59,
20,247,25,8,25,188,22,152,19,231,17,210,19,204,25,102,36,203,33,0,20,239,15,198,20,150,22,247,18,29,11,241,11,17,19,121,18,227,9,4,5,38,6,162,13,205,19,111,21,192,
15,50,10,94,7,117,15,119,31,95,36,19,34,79,24,166,13,119,12,237,10,19,8,104,9,24,12,16,11,102,255,203,233,192,212,143,207,228,214,86,228,199,236,161,238,58,228,103,223,25,
220,9,217,44,220,189,227,150,222,255,216,36,229,59,253,182,4,79,253,235,252,41,245,112,247,252,254,166,246,76,240,134,235,127,233,14,242,166,3,248,25,76,24,125,14,118,254,226,250,85,
1,10,11,186,9,79,18,82,12,92,27,80,39,29,41,177,41,245,32,92,23,58,13,60,255,49,247,247,252,238,254,79,6,84,16,19,18,221,16,99,1,29,243,80,235,186,250,100,14,172,
11,210,249,33,230,121,224,26,228,213,247,125,7,254,10,61,2,67,250,115,235,20,225,202,220,106,237,221,6,90,12,10,5,121,248,55,239,89,227,93,217,94,223,196,234,32,238,173,227,167,
228,184,243,175,0,98,8,218,0,111,3,197,253,196,252,59,251,229,232,191,205,83,202,55,213,155,212,163,208,130,208,125,221,160,240,230,250,210,246,156,232,55,212,162,210,237,221,112,228,212,
221,136,210,81,208,106,210,210,225,48,245,107,248,126,242,61,222,124,217,118,229,89,238,113,246,227,251,247,5,134,17,79,28,69,21,118,27,216,36,136,24,130,1,69,242,187,232,7,233,31,
237,62,248,56,251,129,1,253,2,242,248,146,236,116,229,182,216,52,208,247,217,230,227,34,215,176,194,27,195,249,202,14,210,83,213,138,217,60,211,136,209,99,212,183,211,243,209,149,212,124,
218,44,232,106,244,14,247,64,246,68,228,163,216,122,208,158,209,28,218,61,230,76,221,190,206,235,194,26,194,25,194,25,194,25,194,25,194,76,202,142,215,77,232,220,248,185,247,119,232,110,
220,208,211,76,204,24,209,34,216,45,221,152,224,89,231,122,218,160,210,58,207,198,211,8,212,181,216,115,230,239,233,154,226,35,229,91,235,4,230,87,217,255,210,250,198,25,194,25,194,24,
194,26,194,25,194,25,194,67,194,96,203,238,203,148,194,41,194,216,206,75,212,121,212,250,216,116,220,222,219,182,220,31,226,101,236,187,229,112,216,212,203,25,194,25,194,25,194,25,194,25,
194,25,194,208,208,219,219,25,220,178,221,197,212,103,209,61,211,182,220,160,222,80,227,234,230,167,232,96,233,26,240,58,231,173,216,118,206,15,217,3,227,17,214,206,206,153,215,151,230,126,
230,194,227,242,215,86,210,233,215,102,239,199,254,42,249,141,247,237,10,42,28,91,31,93,23,68,12,33,7,97,15,174,30,190,34,231,23,167,30,99,57,123,55,28,31,194,14,181,4,132,
4,154,16,113,21,204,253,88,231,148,236,116,249,172,4,234,252,200,245,227,248,148,255,46,10,87,11,59,253,204,246,253,254,49,10,220,24,83,31,190,30,220,27,133,29,171,37,164,29,221,
13,74,17,188,25,216,33,17,44,85,38,131,27,104,20,37,20,19,22,122,15,11,9,124,12,11,22,40,37,75,42,170,43,6,42,147,45,84,48,152,52,36,58,232,61,230,61,232,61,231,
61,231,61,203,56,90,47,241,38,191,36,72,34,38,31,109,24,199,14,155,2,76,255,117,255,229,246,96,239,189,233,47,230,36,230,184,236,142,241,213,242,193,240,112,245,16,250,122,248,204,
248,242,251,71,250,252,241,11,249,225,16,170,27,26,22,55,19,250,17,103,21,180,23,2,21,228,14,208,10,217,24,63,41,201,43,107,33,29,20,36,12,137,23,254,35,198,37,32,30,23,
32,163,33,188,32,106,20,203,9,72,6,172,12,149,15,42,18,188,22,200,30,62,27,201,5,210,238,121,235,131,227,26,230,143,244,187,6,5,13,237,24,180,43,137,59,137,52,129,33,35,
28,191,34,15,36,35,33,80,18,213,1,70,0,67,12,141,21,139,13,102,4,118,0,95,5,77,6,45,246,45,231,155,232,123,255,255,16,115,9,38,251,6,248,130,244,41,240,42,234,129,
226,2,226,170,223,182,224,151,224,105,219,233,213,6,216,181,223,161,222,101,216,214,219,25,236,20,247,196,237,106,223,86,222,11,225,133,223,26,212,239,203,166,203,26,210,18,223,99,237,252,
245,136,243,254,246,176,248,55,4,26,8,45,249,215,231,33,232,90,250,195,2,253,2,236,0,69,250,188,255,252,254,217,244,162,238,174,234,21,234,240,241,48,249,30,0,116,0,130,253,137,
237,183,223,234,215,103,228,64,252,72,11,188,11,226,254,237,248,147,3,126,8,101,11,57,3,106,255,122,3,6,16,48,35,253,31,48,35,158,43,43,59,231,61,118,41,38,17,133,254,141,
9,6,31,176,39,68,28,182,5,42,3,2,23,77,18,124,4,9,252,140,253,47,255,167,2,33,19,81,15,47,11,53,18,160,18,45,5,43,2,136,247,132,247,250,6,121,24,13,35,189,
28,16,15,121,10,213,18,66,23,161,3,190,250,54,3,61,24,7,36,75,40,32,48,145,45,152,21,132,9,165,7,193,9,154,23,52,28,75,17,86,1,3,246,228,3,49,16,166,22,165,
26,243,25,144,29,124,39,244,42,18,31,49,16,119,24,225,40,179,48,66,51,118,51,114,45,228,44,87,50,183,42,115,26,174,19,9,23,1,41,168,54,52,48,174,28,236,23,135,37,159,
44,116,43,154,45,181,47,143,40,242,32,62,32,250,26,174,30,56,34,124,36,147,38,130,33,232,33,112,37,59,27,39,23,245,21,73,29,162,35,35,35,64,35,110,34,3,49,28,57,204,
51,192,26,207,9,187,20,60,35,71,43,85,44,89,39,34,28,144,13,73,13,211,26,90,33,220,32,133,34,188,40,71,50,254,59,232,61,85,56,121,41,216,39,212,51,130,45,45,33,210,
25,29,34,185,37,209,35,207,22,161,11,112,3,219,253,90,1,173,5,245,7,89,255,100,241,81,239,24,242,165,243,174,242,115,239,177,234,167,233,82,229,53,231,28,224,250,214,211,220,24,
217,140,215,110,221,36,230,150,229,90,230,168,229,20,235,199,239,66,235,20,222,72,213,20,222,77,240,230,3,75,14,219,21,96,24,192,13,11,6,193,252,92,246,167,251,204,254,119,254,40,
2,211,2,208,252,65,250,146,239,102,239,160,245,8,255,107,1,104,250,99,245,75,247,198,240,47,223,155,214,48,221,167,229,104,225,255,214,153,202,5,201,96,208,230,217,227,232,220,245,87,
249,227,252,25,1,65,253,199,253,222,252,190,1,224,11,216,16,129,12,5,2,168,1,49,7,19,8,191,237,108,219,178,225,108,234,247,254,118,1,177,239,192,233,83,241,40,250,138,12,47,
19,142,5,92,8,55,19,33,23,170,2,206,250,78,255,69,3,97,255,143,250,248,238,139,226,131,213,55,230,0,241,185,234,196,233,136,229,23,230,118,233,22,227,189,228,22,231,155,234,217,
242,171,235,218,229,80,225,119,235,24,246,251,248,222,239,210,224,228,223,205,233,170,234,192,218,25,194,24,194,238,209,161,221,28,221,195,214,187,197,25,194,118,202,122,218,114,226,222,224,195,
221,207,245,110,10,254,10,51,255,184,246,102,255,127,7,207,1,124,251,129,255,117,21,183,40,189,43,13,17,240,247,34,255,16,12,236,31,121,47,239,42,200,30,63,23,152,13,32,7,223,
19,6,35,181,46,234,43,85,26,108,18,77,23,88,33,233,19,178,1,161,251,88,0,160,23,67,31,68,36,203,14,196,9,28,29,22,44,146,28,156,3,80,248,83,9,254,28,251,34,206,
30,25,21,177,14,97,4,167,2,84,1,91,12,113,16,145,7,125,23,222,35,71,31,113,20,68,12,11,11,203,11,105,20,130,37,97,44,254,45,180,47,21,31,114,19,242,8,148,5,70,
247,211,248,138,255,34,21,189,40,22,39,51,12,8,252,174,15,178,35,23,31,253,10,207,8,222,17,231,27,245,34,213,23,119,18,106,20,227,12,6,4,110,11,202,18,60,28,233,34,217,
36,11,24,44,15,128,19,119,23,167,21,176,23,114,18,94,11,236,255,156,8,8,19,99,14,116,254,11,227,81,216,94,225,5,251,112,18,185,22,75,21,229,0,96,247,214,238,172,223,227,
239,189,247,243,239,66,247,0,245,98,4,243,6,76,247,3,230,115,224,204,227,143,229,209,234,66,240,188,239,198,232,90,242,165,246,124,242,114,224,103,218,139,222,219,238,164,254,165,1,155,
252,100,236,75,218,219,204,155,200,54,198,17,195,86,205,36,223,132,223,14,207,75,201,48,211,190,214,239,207,254,199,32,198,99,209,131,219,31,220,70,212,33,204,244,203,96,208,91,207,102,
218,225,207,86,220,250,235,148,238,70,227,135,221,2,228,130,238,39,233,43,227,134,226,63,226,71,235,12,233,146,230,64,236,142,1,212,13,99,12,127,5,168,0,122,9,210,36,21,46,112,
32,94,7,29,247,71,253,88,2,3,244,164,232,111,229,252,235,248,244,133,4,128,14,33,4,73,250,0,253,133,6,71,26,249,39,30,42,162,40,232,26,96,21,53,28,95,29,46,22,84,
8,137,4,18,12,7,23,63,33,182,42,160,47,156,50,162,52,226,43,142,41,198,43,83,40,231,30,133,32,157,33,175,45,249,44,36,30,58,21,56,19,91,18,47,15,37,23,157,37,134,
48,190,47,66,43,9,54,118,60,159,61,58,58,166,50,100,43,229,36,100,35,184,45,12,43,131,30,86,25,202,29,57,35,246,37,65,43,134,45,43,42,244,35,137,14,150,245,47,241,248,
0,124,16,26,22,90,15,135,22,191,21,103,5,91,2,25,0,151,9,189,10,80,10,31,0,142,251,26,6,20,20,56,16,3,251,103,239,110,237,83,241,154,242,39,255,90,6,144,2,180,
241,201,233,89,231,199,225,121,239,39,9,137,8,203,244,130,233,21,240,104,0,96,11,168,14,189,23,230,24,118,8,25,14,33,4,41,247,180,255,22,8,129,8,254,1,128,8,178,20,155,
42,73,60,70,58,176,41,149,23,203,28,178,36,76,34,5,30,151,29,2,36,221,39,224,27,241,10,158,255,126,252,94,6,23,17,114,9,174,255,60,4,228,17,135,31,87,28,211,17,174,
13,122,15,8,24,235,26,68,15,251,254,146,243,173,240,134,252,121,8,115,10,60,16,9,24,20,16,179,8,15,25,160,41,106,39,166,29,45,25,248,33,228,44,124,57,231,61,227,55,1,
56,201,51,72,40,214,31,95,33,222,37,47,32,76,20,181,21,247,27,98,36,14,32,181,22,172,24,31,31,216,29,37,27,87,21,249,10,178,6,115,4,27,7,201,10,7,10,189,3,197,
244,248,232,235,235,241,249,131,253,204,251,131,250,0,250,234,246,23,241,54,240,38,240,188,231,131,222,203,219,24,228,64,229,156,239,103,248,236,240,28,231,200,225,180,236,175,244,186,234,186,
226,125,228,6,240,1,251,90,0,187,238,139,222,217,227,248,239,109,239,162,231,203,233,58,237,126,234,12,229,206,223,11,225,118,216,252,214,116,212,162,205,215,205,180,215,208,228,18,233,38,
227,118,222,128,226,172,225,129,227,16,232,229,243,194,247,82,248,26,253,247,1,224,7,141,5,251,254,72,245,234,235,18,233,134,232,75,227,46,219,182,210,25,194,25,194,225,199,92,223,66,
238,117,232,69,226,28,232,241,235,22,234,151,236,140,247,130,252,1,254,151,6,78,7,191,6,182,3,54,253,165,252,232,2,191,253,200,241,90,238,255,239,244,238,25,233,57,230,194,233,106,
244,139,0,243,12,23,29,11,42,16,36,180,15,215,250,209,240,38,242,152,249,108,245,22,244,99,237,58,228,54,230,220,227,109,225,154,222,233,229,255,249,195,3,67,3,212,255,47,4,198,
6,231,2,124,2,228,1,136,251,33,243,85,233,41,232,114,233,12,237,112,230,123,222,163,229,175,251,161,10,65,15,156,16,132,14,45,6,35,253,164,252,98,3,156,7,126,8,106,18,191,
26,212,14,135,252,203,255,197,2,240,246,17,238,224,235,162,234,181,243,36,1,193,251,8,251,132,2,6,3,222,1,96,2,101,9,251,11,172,8,102,7,12,18,12,22,64,26,219,36,118,
51,11,52,200,50,148,49,20,48,144,26,169,14,188,15,243,7,83,254,41,1,68,18,154,32,106,42,169,39,91,25,128,6,72,251,241,243,62,251,124,9,184,16,179,21,49,30,127,33,220,
22,115,15,220,12,5,5,96,3,149,0,239,252,220,1,216,11,96,22,229,26,180,19,23,17,57,31,18,42,146,44,235,45,200,43,44,39,178,47,60,49,118,30,45,13,52,21,29,43,197,
39,100,18,245,14,75,32,174,41,9,41,240,31,240,23,219,15,197,15,9,27,111,35,80,36,38,28,231,18,84,1,27,240,207,240,132,246,8,242,130,223,166,218,109,219,209,224,186,247,33,
7,228,251,77,233,195,235,165,247,243,253,67,242,101,235,7,225,17,223,121,239,19,249,64,248,193,232,122,229,82,238,22,254,180,4,88,4,162,3,93,4,21,255,166,245,107,230,168,224,4,
230,198,231,51,227,23,223,112,227,79,234,224,240,111,237,232,234,25,227,227,234,173,246,216,242,185,228,29,218,25,217,67,215,64,212,119,209,131,208,32,205,19,206,164,200,52,198,166,215,58,
231,61,239,206,237,208,243,196,251,150,0,60,250,202,245,102,250,122,249,43,244,246,242,57,238,171,233,101,228,100,218,229,217,172,225,252,235,28,242,171,236,5,228,13,230,225,233,47,231,79,
231,99,231,120,234,242,227,93,224,45,219,176,207,241,197,83,196,85,207,202,216,254,215,98,207,9,199,235,202,118,225,175,238,33,230,237,218,242,209,150,206,58,214,159,225,54,229,122,218,120,
200,25,194,25,194,39,210,98,218,46,212,57,196,25,194,25,194,73,196,133,204,160,197,25,194,25,194,25,194,31,203,27,206,105,204,144,200,25,194,24,194,219,201,243,204,9,206,203,206,195,
212,216,212,255,213,116,217,62,216,144,216,63,224,69,229,216,225,112,221,240,223,141,224,198,224,246,222,252,228,233,229,246,237,54,246,204,252,196,248,65,241,70,244,55,245,47,243,5,244,99,
245,191,244,225,237,21,230,72,223,121,222,4,225,41,226,80,214,240,209,84,222,222,232,83,239,87,234,3,227,237,225,17,223,122,222,16,228,211,234,163,237,34,244,114,253,149,1,147,250,69,
247,108,243,37,241,235,236,194,235,19,240,18,244,20,243,49,244,134,247,1,253,17,2,113,3,73,6,46,16,243,19,74,13,66,7,63,1,8,252,146,255,93,7,115,20,35,28,144,24,176,
6,79,246,21,247,30,4,8,10,22,17,115,19,217,15,101,18,108,19,107,17,125,9,165,9,227,13,84,14,73,18,198,26,143,36,73,36,55,27,89,17,47,22,158,41,91,46,216,40,91,
39,207,46,207,53,38,38,39,17,223,6,165,13,155,29,11,42,160,43,82,31,36,18,7,5,120,251,73,250,179,2,68,3,207,1,230,8,166,21,180,31,218,35,126,30,14,27,200,26,255,
29,35,29,93,26,2,24,132,24,164,31,4,33,149,25,177,11,165,7,208,8,187,22,224,37,61,48,20,47,104,32,126,6,117,253,32,3,194,9,16,12,195,21,149,41,103,49,131,42,146,
35,201,32,199,32,150,26,222,29,125,38,179,47,158,54,53,56,79,48,246,41,198,37,123,40,227,34,53,32,14,36,121,45,240,53,190,51,162,40,112,30,211,25,176,26,3,31,137,37,199,
40,178,45,208,56,231,61,231,61,231,61,221,56,117,36,217,21,103,29,153,43,3,52,72,54,42,44,132,34,179,31,83,36,49,42,46,42,168,36,86,37,50,35,97,27,209,22,140,25,127,
25,141,20,219,6,65,251,205,254,138,4,62,255,242,250,254,245,122,247,28,2,5,9,143,12,76,18,238,15,136,19,70,17,7,15,115,17,237,13,41,20,242,21,120,28,86,27,31,26,6,
15,20,6,133,4,35,15,16,16,33,13,197,5,173,4,79,3,149,8,191,4,136,251,183,235,253,238,156,255,199,7,20,4,83,252,127,244,52,242,212,244,94,251,140,247,224,235,231,231,141,
240,145,251,4,1,164,252,183,246,138,239,140,233,123,225,151,240,200,8,102,13,185,244,254,218,59,215,111,232,47,253,94,9,98,9,193,3,112,2,155,1,176,248,185,244,175,250,89,2,45,
12,167,17,226,21,201,22,12,20,185,13,13,10,194,251,47,251,11,13,43,31,216,47,49,59,78,61,107,52,206,38,0,24,59,18,20,23,170,33,157,34,6,20,134,8,163,1,32,4,130,
17,226,28,10,29,70,26,7,28,67,37,175,45,71,48,249,42,195,37,72,24,105,10,219,5,247,9,90,18,253,24,90,22,109,13,136,4,174,1,25,3,144,9,71,18,128,15,104,16,198,
25,250,31,210,33,106,36,106,41,50,40,243,42,103,39,204,34,171,29,56,24,50,24,214,24,50,30,110,34,95,31,106,27,221,31,113,36,82,35,192,28,78,23,193,23,246,19,247,14,239,
4,11,10,113,20,72,34,45,45,143,41,241,33,47,39,253,57,231,61,231,61,232,61,117,56,3,59,58,59,4,49,245,40,205,29,54,28,114,49,231,61,230,61,87,56,212,51,144,49,251,
48,134,48,174,44,166,41,227,45,136,40,239,31,213,31,248,33,207,31,102,22,133,20,165,29,165,38,212,37,79,31,103,27,10,23,177,19,132,22,67,27,39,35,0,40,205,42,76,45,144,
51,131,52,188,43,33,24,10,9,235,19,90,39,254,54,131,52,17,40,5,34,3,31,125,32,124,40,111,53,231,61,231,61,220,55,242,48,48,47,220,45,37,28,212,15,167,14,70,26,206,
31,19,31,42,25,22,20,232,10,191,11,44,15,182,11,212,14,148,14,122,16,116,16,7,24,78,23,27,7,99,242,239,236,110,249,78,1,105,3,90,250,227,241,187,232,200,233,21,247,51,
255,110,248,205,239,155,244,141,245,203,249,86,254,156,255,150,248,218,232,246,223,212,226,40,229,183,226,78,234,80,242,134,238,175,227,80,225,65,230,138,234,38,248,245,6,12,13,58,2,73,
248,94,239,184,238,5,245,196,243,41,230,3,216,118,209,236,205,36,196,17,195,44,200,72,201,154,197,56,197,25,194,239,199,220,211,47,224,8,227,218,221,53,218,41,220,229,219,90,214,234,
209,135,206,49,201,48,199,111,198,126,197,44,197,25,194,25,194,25,194,0,199,25,194,25,194,26,194,24,194,26,194,24,194,25,194,25,194,25,194,25,194,25,194,24,194,25,194,25,194,143,
198,78,201,108,201,201,202,94,210,133,219,248,221,123,212,225,213,121,219,230,219,243,217,31,218,199,215,183,221,5,221,115,213,160,207,94,207,63,212,99,219,153,231,67,243,31,239,86,228,239,
222,123,221,137,220,167,217,124,216,47,220,206,224,123,230,215,233,129,235,10,232,149,224,49,228,108,238,213,244,118,240,166,239,205,243,167,246,33,244,229,238,120,238,11,240,214,247,89,255,111,
4,208,3,12,0,218,255,253,1,164,253,154,245,156,238,132,235,26,242,131,252,118,253,246,252,3,254,205,242,142,238,227,236,255,238,230,239,236,243,59,246,80,245,190,232,238,217,64,219,108,
225,207,226,232,222,139,220,130,222,98,223,26,217,116,211,184,205,51,208,178,216,49,223,67,223,72,218,188,224,41,247,90,9,133,19,35,27,3,31,222,19,114,9,15,5,198,3,245,8,152,
3,0,251,57,241,52,241,86,242,62,245,90,242,17,232,143,219,55,214,171,212,154,217,136,228,169,241,107,1,177,19,99,29,167,24,22,11,55,10,26,14,215,15,198,7,210,7,177,22,59,
31,52,22,39,14,206,12,199,2,167,241,167,244,116,254,0,2,51,1,224,1,81,4,63,13,55,23,106,28,57,21,184,12,78,23,146,43,219,54,27,57,85,58,146,59,32,59,173,58,229,
57,81,54,21,57,14,57,4,58,160,45,191,39,151,44,228,51,193,54,20,40,145,28,130,28,196,35,74,47,244,54,171,48,32,40,189,38,195,35,181,36,189,30,77,22,122,12,129,7,220,
6,123,11,158,10,196,7,195,14,201,29,205,40,26,46,174,45,74,40,246,29,33,19,243,14,76,21,138,29,121,27,216,26,111,30,222,29,114,20,32,10,126,8,93,6,250,10,61,14,254,
13,13,12,140,11,60,12,163,17,141,16,236,8,133,9,244,18,138,18,249,6,10,251,62,250,212,252,18,7,146,9,66,7,25,0,69,249,5,244,142,233,26,229,88,230,15,235,236,240,84,
244,8,240,222,233,34,229,95,228,14,236,119,245,115,248,203,249,109,248,147,241,3,234,238,236,122,243,96,247,141,249,190,0,172,2,45,254,89,250,208,3,94,17,173,20,9,12,34,2,77,
250,76,246,76,234,228,223,37,220,29,220,82,218,57,226,16,237,252,238,110,227,176,218,47,213,142,207,45,205,231,206,184,218,13,224,81,227,32,235,139,245,63,249,60,245,200,243,7,249,33,
2,208,1,103,255,103,255,2,5,70,10,90,8,167,255,213,245,212,244,32,246,140,239,84,236,97,235,219,228,114,227,68,218,149,216,245,220,214,232,101,237,187,235,21,233,197,231,93,226,161,
219,67,220,196,221,97,229,125,241,138,251,141,252,206,250,44,0,5,2,107,250,165,245,69,246,83,242,187,240,183,238,215,237,150,239,168,247,151,250,67,244,0,224,211,208,3,204,105,204,15,
206,29,204,142,198,142,195,251,197,21,208,246,214,59,222,18,229,26,235,100,241,94,245,20,242,14,235,142,233,46,233,45,239,255,243,8,251,172,251,196,251,151,247,104,245,180,249,62,253,237,
1,231,8,192,5,56,4,35,0,23,2,33,248,68,239,118,237,164,241,78,236,69,229,43,228,109,235,194,241,25,241,111,232,24,229,180,233,91,238,247,234,2,232,251,232,246,233,66,228,93,
218,60,217,174,223,35,232,164,240,44,241,74,242,197,243,171,250,45,254,226,253,160,255,215,4,74,15,197,24,141,26,16,30,74,28,118,26,163,19,228,20,173,17,165,9,131,16,209,20,56,
17,91,13,230,13,191,22,55,30,164,33,251,37,181,32,93,27,0,41,115,52,224,41,42,34,99,29,17,27,83,21,113,22,122,25,201,32,20,38,69,42,136,42,226,42,167,38,36,26,218,
19,53,19,8,7,93,9,32,12,160,13,98,17,172,21,79,32,153,34,106,27,125,19,133,12,47,12,141,14,227,8,128,255,56,254,162,6,159,10,19,5,160,255,24,6,175,16,36,26,103,
30,181,25,132,23,141,22,29,23,100,28,141,28,204,30,100,35,87,25,220,5,127,231,45,224,241,235,147,251,20,253,209,244,63,230,53,223,195,218,149,217,133,216,190,224,164,234,145,241,156,
243,70,246,171,239,103,224,105,220,2,237,109,254,187,6,139,2,133,253,169,249,106,253,22,5,31,9,35,13,201,9,24,15,19,26,49,33,226,31,124,24,24,16,196,19,40,16,202,2,213,
247,212,243,110,239,5,233,174,227,71,222,18,217,217,212,12,212,222,216,57,220,142,220,10,223,227,221,172,218,146,208,107,207,175,206,13,211,43,207,215,202,248,196,195,194,156,198,27,201,25,
214,109,227,157,243,9,252,32,3,71,1,216,1,123,255,216,1,10,253,71,249,8,240,113,231,221,226,49,226,23,226,40,230,40,239,250,247,208,251,69,244,143,244,253,254,27,7,175,10,19,
9,218,255,90,245,7,245,184,250,0,255,46,1,7,3,23,3,49,4,39,3,15,6,198,7,251,11,83,8,60,6,192,2,9,251,28,250,80,255,225,255,32,252,126,252,56,251,19,242,223,
235,127,241,15,5,134,19,37,24,47,20,54,12,67,12,198,16,86,26,215,34,22,40,92,39,49,37,78,39,88,49,97,55,238,58,182,55,169,58,212,55,201,55,21,53,188,51,76,52,36,
54,246,52,72,51,156,48,199,54,185,59,16,57,15,55,231,61,231,61,231,61,231,61,232,61,59,58,234,58,177,56,61,53,184,54,0,57,42,58,190,56,67,45,74,35,126,30,67,34,111,
32,94,25,11,12,162,9,3,21,37,34,138,30,81,26,165,27,141,33,208,41,175,44,48,41,35,31,106,23,144,20,233,22,41,28,8,27,103,24,150,19,79,18,194,26,188,37,49,41,254,
37,169,31,88,26,95,24,173,26,127,32,183,38,45,41,0,40,9,40,166,44,131,40,230,42,76,49,132,51,115,51,156,51,249,48,96,47,232,53,187,58,41,58,19,51,202,47,252,49,78,
53,163,47,199,37,246,31,247,33,74,30,242,29,226,31,188,30,83,20,245,10,194,4,100,255,50,1,214,11,87,22,58,24,242,23,104,23,7,26,86,23,174,21,199,25,74,26,89,22,110,
16,215,14,74,20,172,19,54,22,78,22,18,22,8,14,218,10,1,18,130,29,225,26,89,25,72,20,147,11,149,3,140,0,6,5,249,5,159,1,47,248,193,242,236,242,125,246,194,245,60,
240,35,244,249,245,140,239,189,229,112,218,149,223,101,232,144,239,146,236,245,231,124,228,197,228,81,231,3,230,56,226,190,228,35,238,189,233,38,225,140,224,41,225,23,229,94,231,27,238,73,
235,96,222,226,212,214,207,48,209,7,205,133,210,5,214,228,213,15,219,155,221,22,217,59,219,7,213,176,203,159,205,160,212,66,217,20,213,141,205,225,205,202,204,118,206,106,205,30,199,148,
196,201,202,41,203,105,199,166,201,155,206,66,203,34,198,82,194,113,202,218,211,18,223,2,229,136,228,87,233,233,229,201,225,3,224,210,222,121,222,35,223,51,222,64,220,120,214,137,204,58,
203,171,202,100,210,214,214,82,214,164,218,156,227,89,231,143,233,64,227,66,224,34,227,148,227,67,229,125,222,4,227,74,230,104,230,217,230,74,226,81,229,217,229,62,222,111,218,162,215,6,
214,232,213,254,219,228,235,125,249,38,249,113,245,175,236,109,230,96,233,165,234,217,232,52,232,217,237,144,243,175,247,161,242,96,237,127,244,243,248,146,254,57,4,232,7,150,4,200,4,115,
3,96,5,152,0,245,247,31,233,89,225,155,238,240,252,248,2,53,7,180,9,116,10,53,10,20,8,88,6,95,6,222,9,137,7,232,255,180,5,103,12,56,20,103,17,40,255,115,248,245,
253,149,8,20,13,28,11,102,16,199,24,221,23,170,9,124,243,30,238,7,245,232,254,76,255,141,249,160,246,194,247,129,1,103,7,0,5,8,3,85,6,102,7,149,3,76,251,241,246,18,
253,225,5,16,2,155,252,66,250,71,253,148,3,203,6,129,5,187,3,75,5,185,255,111,250,31,245,85,242,32,253,17,3,183,255,166,242,236,240,61,242,232,250,91,0,102,4,27,14,117,
29,86,41,215,53,164,58,155,53,73,45,46,31,7,32,37,36,90,44,152,47,29,48,215,38,220,32,135,26,44,29,194,30,165,29,1,30,185,36,163,45,4,49,144,46,25,53,108,55,9,
51,119,41,201,35,59,35,174,41,162,42,116,34,78,23,2,21,84,26,119,23,75,16,69,6,39,5,83,16,85,24,50,31,6,28,192,25,226,22,195,15,126,5,196,253,230,240,245,243,242,
246,184,242,209,236,126,242,193,252,165,255,90,249,30,236,182,224,242,213,140,215,241,222,243,226,28,226,10,236,102,241,247,243,166,234,194,229,171,229,102,217,116,206,145,195,112,200,87,209,186,
216,232,218,115,223,162,228,16,238,85,247,36,248,253,253,212,252,206,251,68,252,87,252,69,248,16,252,171,1,63,1,247,249,118,241,42,246,85,6,225,13,69,1,143,235,8,225,16,222,133,
228,189,226,155,224,128,224,173,223,97,228,215,240,109,252,132,0,229,254,79,249,64,240,121,231,167,228,192,231,66,235,43,235,147,243,99,247,214,246,20,248,143,255,37,255,254,250,72,244,238,
235,189,227,50,221,128,222,162,227,166,228,231,226,84,221,244,212,89,207,236,206,243,210,107,215,192,221,86,219,137,214,96,212,122,218,208,220,93,218,141,215,100,214,229,212,171,215,84,232,91,
243,4,238,238,222,74,218,23,224,107,240,154,252,118,0,14,252,22,239,48,233,141,238,203,246,96,252,120,245,231,241,166,242,25,249,32,254,103,4,150,0,70,2,77,8,242,14,142,14,232,
17,203,21,64,22,166,19,56,14,40,10,41,9,208,1,60,251,169,245,189,250,49,255,0,3,59,7,243,7,224,2,31,248,210,240,170,240,194,247,182,243,132,227,85,219,199,226,39,247,50,
5,61,18,251,18,149,17,41,14,98,13,172,13,30,10,83,6,210,1,126,255,52,253,195,253,127,2,41,2,70,2,51,252,235,247,44,240,2,237,106,241,134,244,196,249,228,1,98,11,107,
11,119,9,151,7,124,5,142,13,91,17,98,13,139,12,124,20,176,20,220,8,53,255,115,6,69,18,198,19,45,5,213,247,48,243,172,250,7,1,57,0,77,249,249,238,99,229,156,234,27,
248,126,2,37,1,88,248,202,242,201,239,37,250,113,5,205,10,90,9,12,1,80,251,42,246,4,240,84,238,254,240,160,248,57,249,92,240,72,241,117,247,88,253,244,251,99,247,156,243,247,
244,143,253,219,253,28,250,97,243,189,238,155,242,234,249,162,248,61,242,240,238,247,244,235,4,138,8,100,0,252,253,213,0,114,251,166,247,186,239,214,236,34,239,152,255,181,13,171,14,145,
11,15,7,112,9,70,3,255,253,206,2,49,12,238,14,63,6,76,0,39,6,90,14,87,24,130,25,10,18,111,2,246,2,192,10,170,9,226,2,231,245,41,233,95,224,119,229,163,242,251,
0,51,4,164,252,78,248,217,3,75,23,193,26,103,16,117,9,235,19,72,33,38,41,95,37,94,21,128,10,10,8,223,12,161,21,82,23,120,24,54,27,200,17,25,1,100,250,72,2,180,
6,250,247,128,232,89,229,191,236,28,239,221,228,141,219,52,222,150,235,32,251,191,244,33,223,168,204,241,201,206,206,111,210,167,222,28,236,95,242,172,235,76,221,164,209,157,206,250,210,219,
230,38,254,151,5,217,254,237,247,65,250,40,253,4,251,43,251,37,252,135,239,235,233,76,241,30,253,51,8,229,11,25,10,233,253,135,252,84,0,172,4,68,6,248,7,236,6,109,18,178,
35,204,45,50,49,145,55,88,55,202,40,129,27,50,21,11,20,101,23,162,24,36,23,15,20,20,16,112,13,145,14,70,10,141,8,184,13,202,16,175,15,244,17,115,22,119,19,118,6,104,
254,208,253,66,3,45,15,65,18,58,18,34,23,190,29,188,35,74,38,47,36,237,25,53,21,39,19,143,14,146,14,213,18,207,21,83,19,236,13,52,2,43,247,178,247,220,254,38,9,11,
11,112,11,62,14,151,16,136,18,199,27,150,33,80,34,5,39,9,38,171,31,152,25,156,26,196,31,74,35,11,36,165,30,42,25,63,20,66,20,97,31,182,42,11,55,74,60,192,61,176,
57,160,49,24,34,173,25,232,23,145,25,172,32,151,39,123,44,8,46,39,45,157,49,100,57,234,55,40,44,98,25,47,15,153,13,45,12,25,8,116,8,117,11,37,6,249,2,170,1,229,
5,120,2,250,247,146,243,139,246,205,253,249,4,143,4,127,7,33,14,27,20,59,21,75,21,78,15,117,7,61,4,248,5,98,7,226,9,6,11,3,11,216,3,133,250,155,247,192,245,52,
249,160,246,74,241,150,240,92,240,66,240,136,233,44,227,62,236,153,240,51,235,195,236,199,247,205,3,161,6,161,10,233,20,41,28,71,31,43,27,184,12,191,1,71,255,132,3,118,11,48,
19,164,17,150,18,85,22,113,34,232,39,91,33,143,19,243,15,42,11,106,10,209,17,103,31,191,39,217,41,85,45,125,53,101,57,79,60,222,57,46,47,9,36,210,27,173,23,244,21,52,
21,30,24,217,25,89,25,37,25,37,25,169,21,2,19,59,19,24,13,127,14,184,16,155,17,165,11,121,7,60,13,222,15,189,18,41,21,127,28,41,33,197,27,42,15,24,5,129,255,186,
1,60,255,73,1,186,10,59,20,165,10,71,255,46,253,219,255,68,4,175,1,171,254,21,249,158,240,78,237,192,234,176,234,94,244,141,254,186,246,93,230,59,223,218,226,81,239,203,246,244,
249,21,255,26,2,11,5,195,7,5,10,193,7,122,7,163,8,32,5,33,0,79,255,173,5,36,9,3,10,96,12,242,15,208,15,32,12,105,14,52,21,111,25,187,29,77,30,18,20,162,
9,26,14,88,25,56,32,11,29,93,25,200,25,102,22,222,16,41,14,60,7,60,2,119,249,189,246,107,252,238,7,33,13,41,10,244,7,171,13,3,10,38,2,34,248,138,243,75,245,163,
252,64,3,110,8,20,5,14,254,35,248,201,241,214,241,28,244,178,243,47,246,250,243,31,242,155,237,30,238,111,239,130,238,28,235,173,228,129,227,211,228,186,228,109,223,15,218,123,217,103,
221,96,222,149,221,224,208,145,196,63,194,218,198,94,207,45,215,64,217,182,217,157,217,12,216,195,217,139,221,56,225,35,222,89,222,221,226,170,230,171,234,48,239,95,236,14,232,45,230,183,
229,184,232,170,234,162,233,130,234,173,238,144,250,63,0,236,251,170,250,18,0,206,1,137,251,216,250,120,3,194,3,224,5,121,7,19,5,1,0,98,253,200,255,169,7,251,14,117,19,166,
19,123,17,151,11,197,7,171,3,186,3,152,1,8,5,145,10,167,20,170,22,227,22,202,17,159,12,83,3,133,2,192,14,182,23,91,23,52,22,66,19,34,11,51,3,243,0,49,3,156,
12,247,23,164,31,144,29,118,23,11,16,5,10,213,251,51,242,6,239,186,243,212,244,182,246,56,247,150,249,125,250,61,2,1,5,108,6,181,7,246,8,104,1,192,253,109,6,101,22,120,
38,37,49,38,49,184,38,70,32,176,31,206,32,14,33,215,28,69,29,104,29,9,21,61,11,7,8,152,254,221,242,229,237,205,240,129,249,109,6,192,19,2,26,214,25,78,20,217,14,89,
12,210,16,101,23,182,24,245,20,43,11,229,252,209,244,151,247,138,252,100,253,14,250,141,244,40,245,192,247,109,243,158,230,61,224,24,226,231,230,35,221,113,205,25,200,124,214,143,229,78,
228,156,222,73,221,145,218,138,218,228,222,105,230,129,225,214,219,131,223,112,236,140,249,135,4,98,13,163,14,81,12,59,12,115,11,59,4,245,251,101,240,17,233,204,234,18,245,87,3,190,
8,32,5,70,252,245,245,35,240,180,237,238,234,27,230,104,231,250,232,118,232,77,223,181,222,88,228,138,233,185,236,102,240,107,248,222,254,59,4,111,1,46,250,89,246,106,238,196,237,104,
245,78,253,7,0,170,247,87,236,207,226,61,223,245,231,47,253,150,13,185,19,240,16,231,15,112,19,1,23,48,20,188,8,248,255,52,253,250,252,148,3,122,9,205,9,15,11,20,10,151,
11,53,15,250,20,154,28,138,33,209,27,200,27,6,29,254,30,197,35,181,42,189,46,141,45,92,43,227,41,135,40,198,37,72,32,60,21,136,12,205,8,202,12,48,21,3,24,57,26,219,
29,4,34,232,38,221,44,2,46,87,48,112,48,84,52,143,59,48,60,66,50,86,30,200,16,198,13,112,18,53,26,214,33,69,41,217,41,79,38,208,30,11,26,252,18,115,15,250,10,134,
8,145,7,5,15,251,26,159,40,21,46,142,41,59,29,248,20,158,15,78,19,48,22,233,24,44,25,30,30,103,33,83,34,50,36,206,38,196,39,194,32,149,22,30,18,145,18,77,26,161,
30,112,33,153,35,92,37,105,36,238,28,72,24,208,19,225,16,8,19,222,20,71,19,172,20,174,20,188,15,33,8,205,5,168,4,174,2,68,1,151,251,201,247,105,248,61,252,113,255,73,
5,130,7,116,1,166,247,67,243,52,249,125,2,147,9,60,16,229,17,136,12,100,3,188,252,3,3,202,7,77,8,71,3,0,251,216,243,115,248,228,251,103,4,111,9,148,11,194,7,230,
5,159,6,71,13,161,12,73,9,201,7,93,9,49,3,58,251,119,247,209,250,141,5,124,7,125,5,21,3,5,6,220,12,145,16,86,10,64,5,133,255,171,248,76,238,241,235,157,236,93,
237,37,236,243,240,124,244,107,250,239,253,229,2,88,8,78,1,136,248,16,243,25,246,7,249,5,9,221,20,248,27,166,24,218,13,107,3,179,255,19,3,126,7,124,3,225,254,23,252,205,
248,137,243,97,238,172,237,151,240,174,242,73,241,223,231,67,229,105,233,249,241,202,246,87,246,248,243,184,238,99,242,50,250,141,250,154,244,24,240,186,231,16,223,18,219,21,221,54,225,117,
225,28,221,187,214,142,206,152,201,131,203,153,207,201,203,88,199,211,196,175,196,128,199,152,211,116,224,235,236,66,237,108,229,59,216,173,203,164,199,45,204,174,216,14,227,73,230,62,228,156,
226,228,223,40,222,20,227,146,233,233,242,154,244,81,238,134,229,181,227,174,226,178,223,235,222,244,227,25,236,134,243,114,247,157,251,87,1,135,1,57,253,218,248,128,244,163,240,194,237,125,
237,84,243,38,247,241,247,163,243,203,242,222,244,205,248,25,250,155,0,68,4,90,5,200,1,134,253,253,247,20,249,177,254,84,1,251,254,253,0,90,2,218,1,25,254,0,255,255,1,39,
254,221,246,102,240,67,235,236,233,128,230,53,224,34,215,28,215,49,223,163,234,235,235,249,231,153,221,213,213,88,212,238,215,231,212,106,209,182,206,104,213,88,219,245,225,240,230,168,233,162,
224,98,217,66,206,55,197,98,194,124,201,19,213,199,220,6,220,134,216,39,215,132,212,18,214,117,217,139,223,46,227,40,228,200,227,192,222,153,217,33,217,99,221,0,227,105,232,122,231,50,
230,136,225,16,228,54,233,120,242,208,241,20,238,87,231,237,225,49,223,244,223,37,223,202,226,237,236,61,246,2,246,0,238,31,226,181,220,122,221,78,223,11,225,54,229,158,236,60,241,34,
245,44,248,142,251,81,252,171,249,21,245,173,241,153,241,244,242,135,240,67,242,139,249,190,4,29,11,132,9,151,7,149,5,59,4,117,7,181,17,117,26,1,26,223,23,176,24,19,23,236,
22,22,23,182,22,244,21,175,21,68,19,98,13,176,4,232,252,234,252,24,2,73,9,165,14,138,13,101,8,84,0,27,251,232,247,92,242,150,240,31,232,216,229,216,234,179,245,74,0,186,
11,221,16,98,16,204,13,100,15,93,20,10,19,66,12,166,5,143,6,234,8,220,9,120,11,206,18,200,18,153,15,246,11,218,13,38,18,70,22,231,22,95,23,123,22,178,23,144,25,162,
23,171,16,164,14,132,19,186,22,215,19,121,13,24,5,97,254,239,247,54,245,58,245,48,245,192,244,206,240,206,241,222,244,201,245,119,246,204,250,172,253,71,250,209,247,54,255,222,12,74,
21,238,19,26,18,150,12,10,9,242,3,141,6,46,15,209,20,51,22,233,18,103,16,20,15,209,10,204,13,108,13,40,11,178,16,238,28,3,32,122,22,51,4,105,249,79,252,126,1,1,
255,178,246,146,238,52,238,175,240,50,240,80,233,25,229,140,232,32,241,113,244,82,243,213,243,183,250,142,1,101,2,198,1,30,255,106,0,195,0,189,249,2,250,18,253,34,251,107,249,111,
250,153,0,28,6,164,8,29,5,137,0,17,252,61,250,235,251,48,0,89,11,166,28,179,37,119,32,62,19,207,2,161,242,61,235,134,240,76,248,55,252,132,251,119,242,104,237,1,235,222,
234,84,229,178,228,130,233,58,238,207,240,244,242,194,243,242,233,5,229,163,232,211,238,51,246,99,254,99,7,156,8,53,2,218,243,23,232,186,228,162,236,95,247,149,253,108,8,122,16,119,
13,141,10,253,6,189,2,138,254,194,4,250,12,121,19,216,24,64,23,12,13,189,255,243,250,31,248,38,245,40,250,194,254,224,1,214,6,59,9,196,8,104,3,110,255,245,2,11,18,95,
28,82,30,171,23,237,20,52,25,43,27,50,28,63,32,214,34,197,27,247,21,161,23,116,21,76,14,110,14,193,17,252,20,114,22,36,29,66,34,76,28,182,19,217,8,136,0,194,253,86,
0,39,6,68,11,4,11,134,10,234,9,157,8,239,6,4,255,216,248,252,245,86,250,99,249,248,246,106,246,26,248,114,243,137,244,226,252,146,5,3,9,210,7,218,6,126,3,127,1,125,
4,202,255,160,250,100,250,181,0,205,1,175,255,183,2,32,0,19,253,29,4,208,15,58,23,13,19,221,12,39,6,65,3,82,2,199,9,121,9,118,13,73,17,96,25,98,25,18,29,20,
26,7,17,166,253,211,240,209,235,46,240,149,243,142,250,134,1,166,14,61,21,202,22,120,12,2,3,102,5,98,9,233,12,39,10,88,7,223,2,211,255,121,255,24,3,241,4,4,5,24,
7,28,9,45,9,30,7,129,10,40,11,97,5,16,0,139,4,246,5,154,4,185,0,159,247,195,234,71,229,232,234,196,240,125,248,203,255,53,250,171,245,10,246,51,1,170,9,200,16,49,
17,20,14,108,11,70,12,112,6,143,1,188,253,29,1,42,8,24,11,171,11,83,6,134,1,104,249,167,245,76,251,51,254,194,252,117,247,12,240,0,232,228,230,101,236,6,235,96,235,115,
236,69,235,61,228,99,227,250,238,153,249,176,252,66,252,246,240,19,230,29,230,206,233,134,231,145,231,253,248,31,8,119,4,186,250,126,238,80,232,45,233,217,247,237,5,4,13,233,9,152,
10,129,12,192,16,168,11,212,5,188,1,112,253,241,242,82,240,186,247,176,249,20,248,149,252,159,2,35,6,216,6,255,9,236,7,85,10,245,7,196,6,50,7,254,10,212,16,80,22,227,
29,142,31,178,25,240,21,28,24,102,18,12,8,68,1,10,255,67,252,141,248,94,248,209,248,251,243,42,236,255,232,223,237,66,240,112,242,25,252,22,9,183,10,81,255,56,244,144,237,219,
226,206,211,20,204,152,195,244,196,93,206,170,219,65,225,32,223,193,213,173,204,28,197,57,194,22,197,251,195,107,199,233,205,188,215,47,221,160,224,195,224,254,220,44,216,157,205,72,198,88,
197,14,202,72,204,227,206,166,211,87,216,193,217,127,214,13,217,255,218,238,223,99,227,3,231,30,234,243,233,173,234,133,238,171,240,141,241,79,243,235,243,115,244,94,250,6,253,72,254,56,
254,205,2,137,10,150,16,41,14,242,8,255,0,21,254,68,4,201,10,83,9,31,8,151,15,201,24,83,31,67,34,229,36,16,35,146,30,225,26,59,24,147,20,215,24,243,38,68,51,108,
54,35,54,179,54,247,51,63,53,254,50,60,44,14,39,222,40,133,41,28,40,42,40,91,38,29,38,29,38,89,41,92,40,60,34,220,30,19,25,109,19,144,16,68,17,246,22,208,29,151,
31,106,31,149,33,11,37,217,37,191,38,103,39,27,39,41,41,79,45,103,45,40,43,211,42,33,46,207,46,194,45,35,47,203,53,34,58,92,57,114,53,75,54,85,51,173,46,17,44,226,
44,68,54,231,61,231,61,202,56,16,53,170,51,61,52,77,52,125,54,64,60,231,61,231,61,232,61,230,61,232,61,230,61,232,61,231,61,51,60,174,53,54,50,77,51,219,50,106,47,80,
41,48,35,241,28,46,26,35,27,69,27,64,28,158,27,186,24,88,16,188,4,129,1,154,6,138,13,241,17,57,19,180,16,121,15,168,17,127,19,87,18,53,16,41,15,60,12,209,7,182,
5,78,9,72,13,171,15,19,12,136,7,84,5,93,2,1,0,115,2,243,6,161,10,210,10,153,6,94,0,63,254,248,252,50,250,154,247,229,245,0,247,85,245,0,247,34,248,67,248,36,
242,233,236,19,230,31,225,132,219,254,215,169,214,214,211,12,211,57,210,3,208,115,205,167,206,119,208,52,209,106,207,5,210,167,213,245,219,198,223,164,225,106,225,133,227,146,228,58,226,153,
223,232,222,45,226,108,231,97,237,87,237,199,233,43,233,123,232,186,234,232,238,186,241,71,237,7,233,117,225,58,222,89,220,79,227,12,234,125,236,229,234,234,234,185,235,154,243,8,250,251,
253,139,252,199,250,157,245,12,243,160,239,112,236,14,235,198,238,198,242,144,249,162,254,5,0,189,247,51,234,30,232,126,238,156,241,181,244,179,242,16,237,81,229,219,225,98,225,241,225,163,
226,10,231,208,231,165,232,116,229,10,223,4,218,171,213,217,207,128,211,137,214,254,220,99,221,43,227,62,230,119,231,126,228,76,225,144,222,103,218,160,214,104,211,182,213,220,219,172,227,38,
233,217,233,190,232,89,223,109,216,15,213,149,215,25,221,201,220,139,215,199,209,146,208,68,210,186,215,110,220,44,221,55,220,193,220,163,219,203,216,59,222,171,225,253,228,110,224,177,221,60,
226,111,234,49,239,151,235,158,229,200,225,146,219,131,220,75,226,25,227,228,222,111,217,17,216,230,217,182,222,150,223,168,223,192,221,123,219,166,216,26,218,137,221,86,223,210,220,254,211,164,
205,204,209,181,214,169,221,135,226,125,226,183,227,10,227,177,220,82,214,133,209,142,209,90,215,140,218,19,223,106,221,0,219,219,209,18,206,73,208,195,207,214,209,223,213,108,218,17,218,29,
216,86,217,58,217,236,216,126,213,243,208,19,208,87,210,62,216,61,214,69,212,102,207,33,205,75,203,80,206,194,207,83,205,71,199,254,197,68,196,237,195,249,202,109,213,13,219,33,215,46,
209,67,199,115,198,28,201,251,208,72,214,2,214,203,212,81,209,133,211,89,218,198,225,245,231,210,233,42,237,144,243,233,245,237,240,130,232,3,227,139,230,44,238,204,248,169,254,57,4,163,
12,53,18,93,16,150,12,136,10,207,13,88,16,117,17,233,20,114,23,255,18,121,19,177,20,0,21,74,24,100,31,87,36,141,41,172,44,116,48,135,46,167,39,113,33,185,31,60,32,132,
35,65,39,35,40,21,36,4,31,78,33,89,40,141,45,187,46,73,43,160,36,108,29,214,22,63,19,80,18,99,13,90,10,52,10,148,14,28,17,188,15,165,16,167,12,211,6,244,0,246,
250,193,250,236,252,248,250,109,246,132,246,161,250,157,249,232,248,110,249,38,254,30,3,189,10,59,12,86,2,60,250,7,247,140,245,190,244,180,240,183,233,174,238,21,245,151,245,252,241,58,
239,130,239,244,238,15,230,75,219,58,211,80,203,226,201,11,203,234,212,183,223,244,228,94,227,250,224,154,217,127,217,110,223,222,231,54,245,149,251,0,248,249,243,70,245,19,251,75,254,85,
247,200,237,204,238,242,245,95,254,62,3,3,8,88,11,168,18,44,21,247,30,18,39,240,44,74,42,146,37,7,36,1,43,6,54,18,56,156,47,205,34,158,32,124,37,251,39,127,45,36,
42,94,43,195,44,45,50,131,57,37,61,98,61,244,56,154,53,205,48,203,41,122,38,78,38,214,40,115,44,94,49,126,50,229,46,193,41,75,42,239,40,222,39,6,41,10,41,231,37,129,
36,154,37,22,39,227,37,14,36,244,31,77,27,124,27,248,31,132,38,10,38,234,36,184,33,0,34,54,33,199,36,236,37,2,40,200,48,114,52,251,50,59,44,26,37,14,33,28,32,174,
35,27,42,215,42,232,37,61,33,53,34,101,32,237,30,187,35,215,47,73,57,145,54,155,43,138,34,153,33,70,37,106,41,95,39,214,42,104,45,132,47,117,51,53,54,109,53,48,50,77,
45,184,36,237,30,71,29,13,38,232,43,191,48,228,52,200,51,239,53,146,56,87,57,230,51,15,41,171,32,112,32,240,30,237,24,185,20,90,19,229,21,234,24,182,30,56,34,9,34,14,
33,66,36,252,37,138,29,190,27,74,27,202,30,49,35,249,39,86,36,161,32,194,33,147,37,254,37,48,37,167,34,171,37,203,39,201,36,199,29,189,23,138,24,168,26,106,25,56,30,95,
36,128,33,199,23,165,20,21,17,4,19,15,22,181,19,95,6,52,251,92,239,128,233,244,235,54,243,221,249,12,253,89,252,29,253,212,254,235,252,127,244,66,237,35,229,236,227,215,226,184,
233,222,242,125,250,214,252,76,0,133,252,241,246,47,242,50,238,197,231,244,231,236,233,7,241,212,247,64,1,184,255,60,248,62,243,105,233,91,226,80,230,50,235,155,237,36,234,251,230,159,
231,81,240,186,249,218,253,145,0,57,9,21,6,126,253,199,245,200,245,186,243,191,239,66,235,239,229,223,229,163,229,254,231,252,238,234,249,45,255,222,255,239,249,16,246,186,246,240,246,201,
247,240,248,215,1,89,16,244,25,148,34,150,36,102,38,183,32,186,21,102,7,6,251,68,242,10,236,56,242,58,254,117,12,51,21,42,17,199,9,139,0,221,252,177,246,228,239,48,236,19,
241,44,244,182,244,103,251,43,1,225,5,234,9,247,12,17,15,65,19,35,24,19,21,118,12,84,7,24,11,104,12,112,10,166,9,54,7,127,6,5,13,95,19,151,25,154,30,229,24,41,
14,243,7,37,9,148,13,51,16,76,19,217,16,153,14,79,14,35,13,11,8,75,8,45,7,1,7,239,6,180,9,173,4,5,255,116,244,224,240,111,240,156,244,35,247,53,247,56,249,61,
251,140,249,93,245,114,240,201,242,105,249,101,1,144,1,178,2,75,3,161,3,44,255,207,251,99,249,45,245,157,242,146,243,144,243,253,243,66,241,141,239,219,233,111,228,5,222,96,217,233,
210,179,204,192,203,147,206,142,213,52,221,33,226,46,224,130,219,127,213,34,210,168,209,66,212,141,217,9,220,61,217,59,212,44,207,49,206,232,203,245,200,38,196,105,194,166,194,77,196,25,
198,208,198,66,201,190,203,180,208,99,217,168,226,232,231,37,229,41,220,95,214,181,212,209,212,131,212,191,214,109,218,189,222,255,223,137,219,3,215,156,216,224,221,75,225,28,227,200,230,223,
233,209,234,228,234,217,240,190,243,48,242,252,241,90,244,137,244,213,243,24,243,49,241,179,237,220,231,239,227,24,225,228,224,61,225,16,225,0,228,28,229,53,226,76,220,163,218,44,222,248,
227,157,232,235,234,91,235,230,238,234,240,129,238,176,234,128,230,147,229,153,230,67,234,48,239,21,244,25,243,150,242,237,243,112,247,84,249,102,248,40,245,104,243,103,240,17,238,187,241,164,
248,171,254,147,4,53,7,243,6,133,3,130,0,244,0,241,255,142,254,118,251,175,250,197,246,59,241,252,230,142,224,3,222,194,224,46,228,33,229,227,223,209,219,6,217,72,214,123,214,137,
220,30,224,87,227,111,226,8,223,12,214,11,209,225,212,107,220,70,225,122,228,7,228,44,228,162,228,137,224,194,227,195,233,46,239,235,238,106,237,96,237,242,237,50,239,122,237,64,238,142,
238,251,235,160,229,177,224,69,222,121,221,89,227,9,231,99,230,83,230,44,229,37,223,140,222,27,230,95,236,229,239,94,240,89,240,63,241,159,242,116,241,11,241,255,240,41,245,9,249,211,
249,181,249,65,248,12,252,19,0,192,4,167,6,207,6,130,6,104,11,188,20,154,25,232,37,147,43,123,45,66,47,104,48,77,52,193,51,39,49,181,42,53,36,193,30,142,29,249,32,76,
36,89,36,69,34,6,38,198,37,94,35,189,33,158,36,178,40,154,45,42,48,27,49,210,48,102,45,161,42,213,37,128,33,77,32,187,31,225,38,138,49,106,54,233,48,228,37,86,31,63,
31,73,39,231,50,125,59,160,61,114,55,83,44,227,35,68,34,214,38,241,41,138,42,192,40,131,40,242,33,84,29,32,28,44,26,99,17,38,11,20,11,248,12,76,8,103,0,125,251,76,
0,79,3,122,3,185,252,178,245,33,234,62,225,244,222,75,226,241,226,171,229,208,234,71,240,157,239,106,233,248,228,130,226,52,227,79,225,253,220,9,218,151,218,222,222,238,227,156,231,141,
238,110,240,184,241,74,242,69,243,252,239,247,234,91,223,107,212,239,209,7,218,139,227,190,237,64,248,134,5,117,11,97,15,142,13,251,6,115,253,15,247,131,244,105,247,198,250,67,249,215,
248,30,251,39,253,87,253,70,253,13,255,126,1,197,9,51,15,189,16,104,15,35,15,99,15,1,21,117,28,23,27,17,18,194,10,11,5,98,7,13,11,76,12,156,11,147,12,244,12,187,
12,252,14,208,15,132,9,34,4,140,253,162,249,219,253,215,1,36,2,49,253,161,253,82,252,213,251,210,246,121,241,166,235,205,232,228,233,88,233,6,234,193,236,115,240,141,243,102,242,157,
235,207,229,143,232,92,232,107,225,172,218,179,216,240,220,203,227,147,237,91,242,178,244,84,243,16,243,191,236,183,231,211,226,24,221,3,219,39,221,114,225,221,227,41,229,23,227,15,224,85,
226,243,229,57,239,136,245,103,246,231,246,65,249,68,250,245,253,100,4,175,4,14,4,10,1,5,250,255,246,87,247,115,250,11,251,15,1,89,8,15,19,130,26,1,25,247,19,125,11,62,
5,55,2,48,7,182,13,174,15,202,14,35,19,183,23,56,30,243,31,217,30,77,28,103,29,14,30,253,28,33,28,126,28,244,30,81,33,223,35,217,38,62,45,185,52,89,55,120,48,95,
41,182,36,122,37,8,38,30,37,99,34,233,34,99,35,26,34,71,27,39,22,197,19,59,23,214,23,168,24,189,26,232,25,137,17,95,12,61,9,1,6,147,6,23,6,133,5,185,9,248,
14,146,17,157,19,112,16,16,13,61,9,145,1,122,245,71,240,156,243,177,249,53,0,7,11,113,18,226,25,46,29,179,35,174,39,143,40,63,39,75,37,186,32,18,31,70,30,89,30,185,
30,167,38,90,43,37,40,145,33,188,25,80,19,52,21,78,26,26,30,79,27,226,21,211,15,209,11,65,8,106,10,206,12,17,15,200,16,192,18,241,12,95,4,156,4,163,11,177,15,172,
11,37,5,120,252,118,245,225,244,64,246,161,246,246,246,229,248,20,243,133,236,78,236,90,243,69,250,104,254,223,251,42,251,247,247,217,242,174,236,53,239,12,247,220,4,110,17,227,16,254,
13,85,5,148,254,210,252,254,254,98,0,157,6,45,9,200,6,203,0,91,247,224,240,187,239,20,248,166,255,19,5,200,7,149,9,93,8,35,5,194,3,216,0,107,253,230,245,79,235,202,
231,172,233,111,239,8,245,137,249,149,253,60,1,208,6,65,11,192,16,32,18,86,21,154,21,229,19,126,24,225,31,168,31,162,29,45,28,121,22,80,16,3,18,104,24,250,29,255,28,45,
32,173,33,9,37,193,37,195,36,183,33,196,32,31,29,196,29,68,25,199,21,95,21,100,24,130,25,51,20,14,11,248,1,48,252,220,251,69,255,12,8,46,13,28,12,4,6,40,3,127,
2,216,254,235,253,168,254,192,1,13,8,155,16,200,26,133,35,2,37,191,34,39,30,177,23,73,18,70,14,1,11,22,9,144,17,188,18,4,19,229,17,6,17,182,14,123,12,211,11,94,
8,125,4,121,253,184,249,51,251,230,0,210,3,193,1,32,0,177,249,3,243,174,237,242,237,34,239,215,238,91,239,122,241,246,243,2,246,99,247,67,242,14,232,156,223,98,220,7,223,185,
228,190,234,144,241,158,244,17,241,148,237,133,232,225,237,173,240,131,239,193,233,25,230,172,232,13,235,95,237,151,238,103,240,230,237,34,239,161,241,180,244,138,247,73,255,226,5,203,0,44,
248,190,245,62,248,248,250,52,248,109,243,127,234,110,225,81,223,234,230,123,245,96,255,128,255,170,248,127,238,151,225,135,216,162,220,0,227,248,228,16,229,190,228,165,225,133,224,22,221,132,
222,233,226,211,231,161,228,174,223,181,221,184,224,36,229,214,231,110,232,165,232,41,234,20,241,223,250,127,0,130,248,3,236,100,228,65,224,4,228,196,239,252,251,253,255,180,253,12,252,34,
252,13,255,122,254,186,0,66,9,155,15,238,14,202,10,23,13,174,14,194,11,44,6,63,0,139,255,143,255,19,252,240,251,194,255,189,254,58,251,179,247,183,242,61,241,27,240,169,243,166,
241,104,238,146,237,231,241,108,250,76,2,132,6,18,0,7,243,113,233,136,234,121,245,174,255,59,6,235,5,132,255,154,251,252,251,48,4,60,7,86,13,114,20,149,18,7,6,155,250,193,
245,53,0,166,4,103,254,208,244,200,238,28,232,172,223,101,220,226,212,242,207,123,213,223,222,236,225,76,220,239,214,242,208,81,205,220,206,131,211,64,214,218,213,157,216,77,221,211,222,154,
222,147,228,3,242,72,251,98,254,44,253,233,0,167,4,7,6,90,6,194,5,211,4,221,255,18,255,148,0,82,6,111,6,195,7,74,15,195,25,54,33,232,33,139,26,177,15,154,4,225,
2,2,10,16,16,233,8,37,252,17,244,58,242,189,244,77,243,138,236,20,231,143,231,97,235,184,241,68,250,54,1,171,3,2,1,40,3,155,2,16,0,255,246,89,243,209,245,91,255,114,
6,153,8,80,12,50,14,116,16,89,18,182,20,251,19,180,14,103,9,151,1,89,252,111,249,205,252,74,1,211,5,197,5,81,4,137,5,253,9,15,15,241,18,62,21,156,21,35,18,22,
17,68,15,31,14,236,4,48,252,199,253,34,3,84,8,146,10,119,13,232,15,48,18,90,17,146,16,248,14,15,12,125,12,32,10,33,9,100,11,121,11,112,7,162,2,34,4,59,4,215,
255,61,250,68,245,151,245,79,246,235,244,165,242,57,240,185,235,205,231,39,230,111,227,38,226,120,229,28,235,69,237,188,232,182,230,99,229,254,234,235,239,182,239,154,237,202,233,57,223,187,
214,35,214,62,222,16,233,202,239,249,243,177,238,225,227,232,218,94,219,62,223,121,228,224,231,45,234,178,233,248,231,5,233,98,232,140,230,202,230,14,230,143,231,54,230,214,228,158,225,77,
225,146,228,68,228,16,233,98,237,35,234,146,231,139,226,105,221,230,217,6,216,168,213,10,215,123,225,108,235,119,242,250,248,125,255,38,2,0,255,169,246,119,239,116,236,137,237,33,244,93,
247,86,246,87,246,132,248,109,254,37,5,104,7,22,7,39,9,18,13,179,16,57,18,158,14,17,12,4,15,2,20,58,27,29,35,17,42,93,43,236,39,149,39,136,38,99,35,164,29,24,
25,187,22,41,24,113,28,176,36,144,47,110,56,111,60,165,61,143,57,145,52,151,49,213,46,76,43,63,41,127,38,235,38,223,39,222,34,137,30,66,32,164,33,135,38,138,44,238,44,139,
40,91,37,228,37,37,39,193,39,74,40,124,36,73,32,235,27,114,26,9,20,202,14,125,12,164,15,181,19,86,21,3,13,73,4,204,2,113,3,143,7,11,12,196,14,86,16,112,13,124,
5,36,251,48,245,19,246,4,249,15,247,178,246,46,245,59,243,238,241,4,242,99,244,231,243,16,243,211,241,24,239,49,235,36,233,113,230,1,230,41,227,30,224,125,221,66,217,175,210,243,
205,166,202,30,204,145,207,77,210,210,211,60,206,217,202,249,202,187,204,123,203,92,202,60,201,126,203,89,206,123,207,221,206,237,206,213,213,161,221,245,231,157,238,39,239,87,234,25,232,225,
231,175,233,199,232,164,233,85,232,184,225,248,217,41,217,224,222,188,230,235,238,8,240,224,238,36,237,61,237,186,243,156,250,156,254,38,254,158,249,36,242,59,240,9,243,33,246,58,244,139,
237,129,231,120,232,156,235,251,239,249,241,112,245,118,251,147,253,105,253,19,253,130,250,235,247,84,244,151,243,238,248,207,3,191,10,149,14,236,13,58,12,52,4,92,0,38,2,170,2,173,
3,85,4,195,3,207,3,146,5,35,6,214,3,41,0,157,251,129,251,217,0,119,10,105,15,161,20,76,24,11,21,138,13,235,5,195,254,184,251,62,251,96,250,102,249,159,252,194,255,100,
1,245,2,102,6,187,7,168,8,97,6,196,3,53,0,163,252,97,0,43,7,239,12,143,13,32,15,12,14,128,7,57,254,194,250,117,248,63,246,170,247,150,252,20,0,251,255,121,253,122,
255,151,1,183,255,189,252,75,248,240,244,219,242,176,242,13,250,53,253,50,249,0,243,123,238,18,232,253,224,123,226,101,228,255,228,95,229,124,233,154,234,198,235,67,233,204,226,185,219,111,
217,70,220,40,224,19,230,10,246,11,0,0,255,199,252,178,250,14,242,134,232,189,227,193,230,177,241,113,249,105,255,155,255,56,250,108,245,215,239,138,233,86,224,164,225,216,231,126,246,150,
1,63,5,91,8,176,3,104,254,248,249,209,250,104,1,66,5,144,9,5,11,182,13,245,17,75,20,230,23,171,35,106,44,8,45,107,42,196,37,217,34,106,32,253,34,224,36,246,34,41,
33,11,36,218,41,57,50,238,58,42,60,193,61,113,58,96,54,203,50,121,54,253,54,179,58,130,58,13,54,152,47,128,41,58,43,114,45,173,48,65,46,89,39,210,26,53,25,174,28,203,
31,126,34,245,33,226,25,210,15,135,6,77,3,63,3,253,8,151,17,249,27,195,36,9,41,166,47,28,57,245,59,145,56,42,51,25,39,20,33,175,33,5,39,148,41,58,39,51,32,108,
30,150,33,202,39,181,43,54,45,164,45,214,44,171,47,206,47,16,43,126,36,203,31,55,28,210,20,10,13,19,10,192,5,95,6,106,6,248,7,235,8,205,13,84,17,116,17,236,12,157,
2,49,253,252,252,81,254,222,0,31,2,37,5,51,9,177,8,106,5,79,3,12,3,47,1,7,252,20,243,236,232,155,224,68,221,52,225,191,232,253,245,70,252,201,252,251,250,93,246,14,
245,83,242,149,239,250,236,15,234,92,231,25,231,209,231,84,231,236,229,202,222,201,217,198,216,104,218,145,228,7,238,131,240,132,235,116,231,3,226,16,219,169,215,246,214,15,222,90,229,112,
238,166,240,91,235,53,232,115,232,29,239,102,245,192,248,218,248,178,247,188,246,173,244,135,248,49,252,130,2,244,9,211,8,59,4,56,254,2,253,89,254,49,3,231,6,12,9,36,4,135,
0,212,252,248,254,62,8,96,19,175,30,62,32,163,28,13,24,251,28,135,32,77,34,18,32,244,31,147,39,0,46,199,50,203,52,148,46,208,39,110,32,99,28,238,27,170,34,23,38,37,
37,57,32,61,27,206,29,155,32,139,33,118,31,191,28,245,30,150,35,162,31,75,27,66,26,211,29,52,39,109,49,36,55,84,56,226,54,113,51,53,50,219,47,228,45,245,40,159,39,197,
39,114,41,179,42,188,43,138,42,131,39,126,34,176,29,175,32,149,40,84,46,74,47,75,47,195,45,161,41,249,43,65,46,43,43,108,39,61,33,199,24,48,22,157,21,144,21,252,23,101,
21,18,17,50,13,144,10,113,6,122,3,64,5,14,4,117,4,252,1,32,0,21,3,100,5,224,0,41,253,123,250,116,1,47,8,64,10,91,6,118,1,62,253,251,250,199,253,195,3,1,
12,86,13,216,7,129,253,30,247,210,242,115,246,220,249,130,251,134,250,226,247,234,243,179,245,168,250,108,4,44,8,9,5,159,253,205,248,114,244,54,246,154,254,173,0,16,251,201,238,87,
229,39,228,174,231,243,236,93,242,39,246,153,244,125,242,17,237,70,233,24,228,104,229,160,234,115,239,61,240,195,241,22,242,102,242,201,240,246,239,80,241,139,242,215,240,232,236,32,238,53,
240,6,249,86,254,159,255,138,252,201,248,99,244,116,240,254,233,138,231,55,231,93,228,79,227,57,233,153,241,255,249,41,249,254,242,195,234,246,224,197,221,236,221,95,228,130,229,11,227,141,
226,144,225,155,223,93,218,145,211,9,206,247,209,125,218,235,224,242,228,242,227,96,232,206,233,50,236,252,233,245,233,242,236,31,240,175,242,164,246,230,246,33,244,81,245,158,251,155,1,107,
5,48,4,30,8,86,10,190,7,150,1,226,253,240,255,191,6,27,15,218,18,106,19,6,15,0,15,235,19,11,22,219,22,5,19,155,16,224,12,81,11,81,10,205,10,117,14,183,14,37,
16,207,19,54,18,231,13,160,10,200,11,162,10,200,8,9,4,168,255,23,255,94,4,63,6,218,4,108,0,130,246,10,238,178,234,39,235,167,235,199,238,145,244,42,246,35,245,203,240,1,
235,26,233,60,231,167,229,235,227,113,229,189,231,139,229,97,227,138,226,125,227,2,227,233,225,107,225,8,227,82,228,41,229,93,227,213,221,147,213,201,210,214,208,116,207,227,205,102,201,31,
197,16,199,57,208,228,219,102,228,10,231,62,229,150,225,147,226,175,228,131,232,107,234,148,233,226,232,91,233,178,232,217,232,62,236,180,242,50,248,163,254,136,255,144,253,254,245,184,238,247,
236,85,244,3,248,228,252,140,4,157,7,14,4,113,255,57,251,87,249,94,246,182,246,157,248,22,251,228,252,52,1,35,5,40,13,173,15,189,12,143,9,18,13,189,16,36,20,116,17,133,
13,159,7,182,1,131,248,64,245,212,248,226,255,22,7,20,14,40,17,134,12,113,5,3,1,187,1,82,7,93,12,60,11,221,4,110,254,155,243,125,235,83,232,238,229,108,229,186,231,80,
239,128,240,161,236,198,231,100,230,125,231,232,233,150,231,154,229,90,229,203,234,249,242,120,249,67,251,22,247,156,238,146,234,62,238,49,251,224,8,26,11,190,5,68,255,59,242,182,233,83,
236,240,243,204,251,188,1,253,7,197,11,113,9,213,4,71,252,93,244,109,242,170,240,37,238,125,236,21,238,228,240,11,245,120,247,29,244,193,243,218,244,155,248,159,250,203,250,32,0,147,
4,157,7,162,8,213,5,35,253,176,250,67,252,210,0,44,6,245,11,230,14,79,11,82,7,223,2,75,3,188,6,115,11,216,13,255,10,139,3,42,253,201,252,165,0,41,10,130,24,57,
37,51,44,150,43,142,38,162,34,49,30,209,28,152,32,143,31,179,26,114,20,103,17,51,15,76,16,2,22,78,25,196,23,72,18,155,14,234,13,106,13,43,20,38,32,252,43,236,46,166,
41,61,32,184,28,75,27,130,27,252,28,240,26,230,26,107,33,169,38,148,44,92,45,252,42,55,32,248,23,246,18,36,19,214,19,194,25,180,29,254,28,119,23,11,14,112,6,212,4,236,
8,247,10,175,5,21,253,210,250,219,254,54,5,182,6,42,3,241,252,157,248,31,246,136,244,210,242,64,244,157,247,146,250,125,250,250,248,92,247,0,250,200,254,139,1,164,0,51,0,20,
0,63,252,228,248,134,245,203,246,82,249,64,253,152,252,70,248,118,247,28,251,115,1,140,4,180,252,91,246,30,241,152,238,180,239,155,244,222,249,82,2,119,10,198,9,137,5,38,3,88,
4,235,4,20,3,7,255,71,250,113,252,90,3,218,9,21,12,242,10,157,6,50,1,222,253,138,1,227,4,88,9,254,11,87,10,82,4,164,250,99,245,224,243,157,245,202,250,221,254,100,
247,179,236,213,227,80,216,135,209,55,212,87,215,79,217,251,219,160,221,164,224,130,226,34,229,67,230,64,229,108,223,67,220,74,218,58,216,126,218,42,220,69,226,200,232,36,236,177,229,167,
219,53,211,112,206,190,208,124,216,137,221,170,222,116,222,2,223,168,229,203,237,208,239,62,233,64,221,208,213,143,212,84,210,179,206,156,205,88,205,107,209,97,215,53,219,162,217,35,215,243,
213,174,218,21,224,90,224,192,222,191,217,84,212,227,212,225,216,183,219,212,222,175,225,75,223,234,221,63,222,149,224,209,228,58,230,96,228,89,228,93,229,83,235,67,247,89,0,228,1,253,
251,109,245,199,242,230,244,229,251,132,5,8,8,26,5,5,1,208,250,132,243,119,238,44,239,236,240,198,240,196,240,228,241,23,242,218,239,63,242,158,242,82,234,58,225,59,217,229,212,212,
211,183,216,96,219,201,224,84,226,125,226,135,229,247,232,160,236,15,235,17,233,53,231,29,231,135,233,164,237,105,238,11,238,39,235,42,232,198,230,88,233,212,238,171,240,162,241,233,238,174,
231,152,227,50,229,138,235,4,243,251,241,159,238,6,238,215,238,172,236,107,237,46,241,77,244,204,246,176,248,109,252,149,253,219,249,214,245,76,242,71,241,115,242,141,248,13,252,200,249,171,
247,7,250,165,0,109,3,81,4,125,6,149,10,84,14,177,19,142,23,131,25,42,26,172,22,210,19,94,19,63,20,149,17,8,10,180,4,244,3,134,6,251,9,7,10,131,3,211,249,29,
244,124,239,77,243,55,254,66,9,111,13,255,8,227,4,86,3,150,5,69,10,41,15,136,18,90,17,171,16,171,18,187,16,246,12,80,14,32,23,236,26,66,27,230,25,220,25,95,22,22,
19,106,18,168,19,163,20,110,21,18,21,198,22,235,25,220,23,56,17,106,11,24,11,16,13,80,20,246,29,52,40,124,45,161,38,96,30,23,23,158,16,118,15,160,22,154,30,128,35,178,
35,106,32,230,26,90,23,1,19,235,16,2,19,161,23,74,31,144,34,8,33,224,27,145,24,243,21,100,22,168,24,227,27,160,29,240,29,119,32,88,37,255,40,243,44,219,49,128,52,165,
54,252,54,66,52,12,48,219,42,61,36,249,33,179,33,207,30,251,23,192,19,7,18,32,20,157,28,150,36,24,36,48,32,12,29,251,26,241,24,123,26,250,27,87,28,95,33,11,37,50,
35,22,33,99,35,84,39,75,41,213,35,13,30,141,31,137,42,236,51,136,59,195,59,80,52,83,42,76,36,134,34,68,35,68,32,95,28,5,25,134,22,65,23,150,28,17,34,160,33,90,
24,255,18,249,22,12,31,180,37,41,41,176,40,221,38,119,36,252,29,175,17,19,7,222,1,228,3,187,6,76,8,9,11,0,19,200,24,64,30,143,35,242,37,199,32,102,26,38,20,58,
17,186,17,140,26,100,38,49,48,243,50,26,50,90,45,3,44,30,46,152,44,197,34,219,23,135,13,186,13,101,22,27,31,104,35,247,33,155,26,155,17,70,8,219,3,84,4,250,6,122,
7,82,1,52,246,101,237,229,234,236,241,39,252,243,5,187,12,217,14,35,10,131,0,248,250,32,252,145,7,77,16,46,17,31,14,146,10,191,7,101,7,164,11,75,12,101,11,54,11,40,
9,35,6,227,1,36,252,94,246,180,243,99,240,148,240,81,238,131,237,179,236,164,242,125,244,31,247,148,243,177,240,189,235,121,237,51,239,90,237,162,232,36,231,52,229,74,221,37,215,147,
219,74,228,112,237,8,242,116,238,116,233,169,229,73,225,86,228,238,229,228,228,72,226,58,226,234,222,184,224,70,226,8,226,225,222,122,221,234,221,255,223,218,227,47,231,94,232,95,232,122,
233,254,233,143,235,100,235,243,230,82,227,30,223,234,223,207,225,216,227,148,225,151,225,121,223,134,227,130,230,46,233,34,227,154,219,29,213,162,210,83,218,17,228,20,235,177,238,113,233,85,
227,247,221,100,220,95,218,111,218,50,220,206,221,93,229,172,236,204,241,149,240,245,236,203,229,79,228,103,230,213,229,151,230,38,230,152,231,180,236,188,237,242,232,228,226,213,224,232,224,133,
224,230,226,51,230,127,234,97,240,5,244,150,244,203,244,252,242,141,243,168,243,3,244,115,245,106,245,153,248,87,249,163,248,109,246,187,241,83,234,232,228,47,224,160,223,87,224,210,230,234,
238,57,247,81,248,159,248,121,245,195,241,154,237,33,239,148,240,144,241,242,243,184,248,143,250,24,246,113,242,242,240,193,238,167,238,136,240,141,243,14,248,167,248,100,246,232,243,22,243,105,
238,47,237,66,242,250,250,80,4,222,10,159,11,16,9,101,8,197,9,224,12,202,16,106,20,246,23,30,27,0,26,92,21,27,17,186,11,95,4,216,2,58,8,25,11,92,12,244,14,41,
19,36,22,192,26,73,28,167,28,20,22,187,12,191,5,16,3,117,3,146,2,141,4,63,5,98,4,0,3,72,6,3,14,104,18,125,18,162,21,38,23,221,22,109,17,93,15,59,10,166,
5,49,1,37,253,43,252,51,255,169,2,110,5,253,10,149,12,65,10,55,7,211,5,10,10,240,17,119,22,227,20,132,17,67,11,158,3,159,1,195,5,83,7,177,1,31,246,228,237,41,
234,87,236,174,243,166,252,29,4,142,9,140,9,171,5,197,255,116,4,28,10,132,10,158,2,104,252,37,248,2,249,73,254,31,255,197,252,193,246,205,244,109,248,192,254,225,2,232,2,32,
0,169,250,131,242,111,240,157,238,129,240,36,243,67,240,38,236,103,230,183,227,164,221,16,217,13,213,235,207,240,201,123,202,235,207,249,210,139,218,10,226,180,226,141,220,163,214,60,210,47,
208,246,207,70,212,39,217,31,220,62,217,46,214,23,209,207,206,227,205,135,201,241,201,7,206,177,211,15,213,98,218,199,224,123,229,32,232,134,237,251,237,40,233,221,228,44,229,14,229,7,
230,124,230,3,237,171,245,221,250,123,253,13,253,238,249,143,248,58,250,218,254,28,3,94,5,138,4,144,2,165,0,59,7,250,13,98,21,94,22,146,19,3,13,68,5,95,5,149,10,249,
17,39,25,164,26,247,25,75,24,64,26,161,27,145,28,147,30,226,33,130,36,233,35,131,33,206,30,213,31,159,37,219,41,115,41,162,38,172,36,71,35,59,34,21,35,109,34,238,36,128,
42,83,48,179,49,42,50,110,47,2,42,208,41,210,44,47,46,14,47,81,46,199,41,164,37,19,32,211,24,77,26,189,29,137,32,4,35,89,40,30,45,27,48,77,50,13,50,243,47,224,
39,32,33,175,25,52,23,0,24,155,27,238,29,182,32,25,36,49,34,154,28,193,26,158,26,227,25,235,27,37,27,81,25,216,21,48,20,104,21,229,21,109,21,37,17,17,8,242,1,150,
1,131,6,59,14,229,17,193,20,171,23,247,26,148,27,182,23,246,14,134,5,207,255,201,3,245,9,254,12,140,10,94,11,67,13,66,15,165,13,86,7,231,5,159,5,43,2,0,2,60,
6,246,13,191,17,208,20,133,18,197,12,201,7,224,2,15,249,118,242,37,241,141,244,194,248,58,252,27,254,15,251,45,250,74,249,209,245,55,248,113,250,137,247,24,244,249,242,119,250,168,
4,132,17,180,20,43,18,30,13,176,2,246,248,56,244,54,243,42,243,83,243,221,242,17,242,140,242,81,243,170,240,223,241,35,246,101,246,154,241,54,233,17,225,57,214,53,209,175,211,58,
219,222,224,124,230,126,236,86,238,49,233,190,224,219,216,140,215,206,214,127,215,124,215,143,219,3,226,85,229,146,225,83,222,70,222,146,227,55,231,22,232,229,229,8,227,130,225,17,227,155,
226,1,224,32,222,241,222,82,219,250,214,208,211,197,202,213,196,17,198,142,202,13,208,123,208,183,205,53,202,90,196,94,194,228,195,196,198,185,201,227,201,143,202,236,204,98,203,214,204,138,
207,126,211,215,214,131,210,45,207,204,203,164,210,226,223,194,236,217,243,29,242,113,235,108,230,71,232,97,235,163,241,0,243,235,242,182,239,1,239,122,240,203,242,215,238,202,233,163,231,77,
239,236,252,100,7,125,10,118,10,249,4,74,1,128,253,231,249,174,246,121,246,109,246,56,246,144,249,176,247,162,245,89,246,255,250,19,254,249,252,95,249,163,251,118,0,93,7,72,11,16,
11,112,8,129,7,141,9,31,15,235,18,24,18,241,17,192,17,28,17,175,13,24,6,189,0,106,255,100,0,245,254,222,253,212,252,50,251,78,248,6,248,120,249,87,254,159,0,152,0,121,
1,97,2,182,4,87,6,89,8,61,7,171,4,174,4,15,6,176,6,53,5,180,0,113,0,111,0,87,254,16,250,56,242,42,235,195,234,69,241,84,250,41,0,21,9,8,17,166,17,40,
9,224,1,45,254,84,252,194,0,154,3,121,4,170,6,42,12,211,15,82,15,160,12,175,7,77,0,176,252,232,253,170,0,225,2,48,5,84,9,30,11,126,16,84,23,186,28,23,29,239,
25,62,21,87,18,166,12,3,10,78,7,139,6,230,9,137,9,104,12,233,20,250,31,189,35,254,34,127,32,57,33,204,37,44,42,170,44,241,43,83,40,28,37,8,37,135,35,114,34,243,
33,224,37,29,40,93,38,192,27,180,16,190,10,131,10,97,13,95,22,95,33,53,45,55,48,161,44,130,40,255,37,177,35,34,38,118,35,151,29,20,27,152,32,7,41,200,44,82,47,50,
46,83,43,181,43,107,43,96,40,150,37,196,38,101,45,199,49,51,47,29,48,39,47,184,44,241,43,19,44,212,41,11,39,245,35,153,34,101,30,140,22,25,21,41,27,216,31,26,35,36,
36,231,34,44,29,102,25,207,18,173,10,101,4,19,6,189,10,66,13,102,12,136,15,71,20,247,24,246,25,93,20,100,13,156,5,16,0,222,253,176,0,163,255,161,254,47,1,136,2,203,
0,81,3,247,6,190,9,8,8,183,2,43,0,184,254,61,255,18,252,246,248,30,244,216,236,102,231,198,233,69,242,94,249,178,1,62,3,93,254,25,249,141,249,44,250,52,253,100,254,132,
0,227,1,80,0,96,251,202,248,219,251,163,252,72,251,220,249,169,251,24,251,116,255,246,0,58,254,150,252,140,255,210,0,7,3,114,3,210,3,17,2,45,0,158,1,167,1,117,5,224,
7,246,11,100,16,95,19,31,18,174,16,122,10,156,5,114,4,254,9,80,17,48,20,156,15,82,9,239,1,210,254,21,255,132,1,164,5,227,3,79,1,195,254,88,254,236,255,238,4,248,
13,106,21,41,20,244,13,81,7,111,254,238,246,1,241,163,237,99,238,153,238,23,238,36,239,30,242,104,245,27,244,159,242,162,241,136,240,12,237,201,232,210,227,151,228,31,224,250,211,128,
203,91,204,183,212,193,219,79,221,49,220,123,213,171,205,136,198,11,195,116,194,60,198,68,204,99,210,139,213,3,215,174,212,72,211,56,214,64,221,130,229,213,236,125,240,3,239,238,233,128,
225,157,221,188,225,179,232,226,240,175,250,213,2,29,3,239,251,225,246,231,245,20,247,205,248,50,248,195,247,83,251,125,3,83,9,109,10,209,4,241,251,212,245,218,246,205,252,51,3,215,
11,13,13,147,9,0,6,231,3,4,7,238,13,32,23,77,30,177,33,38,30,249,25,161,24,57,30,219,34,44,34,214,27,65,19,187,12,44,11,59,15,114,21,251,31,28,38,145,42,12,
43,66,40,45,36,112,31,2,26,232,14,140,7,218,6,90,9,186,13,39,18,75,16,178,11,1,7,70,3,15,252,134,246,42,243,77,239,81,236,77,237,13,240,11,241,182,241,89,238,77,
237,50,237,83,240,186,245,34,250,4,251,235,241,156,227,85,218,42,212,86,217,117,227,75,235,10,237,124,235,4,236,176,240,71,248,156,251,220,248,48,241,235,233,154,225,229,218,60,218,163,
220,12,226,118,229,205,232,102,239,133,242,169,245,18,250,94,251,251,247,118,240,205,240,205,247,137,255,182,255,237,249,65,246,58,251,207,251,162,251,155,252,83,1,1,2,145,0,217,252,244,
246,175,242,112,245,77,251,239,254,148,5,235,13,29,18,89,20,150,21,2,22,194,21,137,21,113,15,84,8,228,1,119,254,219,253,127,0,241,2,220,254,196,247,117,243,10,242,229,246,149,
254,233,4,213,1,30,250,231,245,126,246,98,247,69,246,184,246,252,248,29,0,49,4,15,5,26,6,202,10,171,13,214,14,217,12,242,9,55,9,52,11,201,12,240,11,237,13,225,18,91,
20,51,24,47,33,162,42,97,49,208,47,244,39,69,32,234,21,144,13,189,2,47,252,180,254,136,4,228,9,160,14,30,18,46,20,213,20,138,20,13,19,153,16,107,15,167,14,137,14,44,
15,101,15,217,16,88,20,145,21,125,19,247,15,236,12,68,12,99,12,85,14,30,10,101,1,52,252,63,252,183,252,255,250,144,250,111,250,23,250,242,251,94,253,219,255,241,254,190,252,233,
249,3,248,164,247,56,250,55,251,185,252,241,250,16,251,240,254,155,6,208,10,192,6,178,1,171,251,108,248,207,245,241,243,3,239,110,235,20,236,206,240,26,247,105,254,46,253,200,245,82,
242,186,240,88,241,93,241,158,244,11,246,80,243,233,238,43,235,51,233,130,235,49,238,85,243,165,243,81,241,21,242,160,247,58,250,253,249,24,245,171,236,100,234,187,233,75,236,166,237,7,
235,63,230,171,230,117,236,1,245,202,248,140,246,165,241,174,237,164,237,242,240,80,240,103,236,145,235,34,232,63,230,69,230,98,230,191,234,18,235,31,233,37,232,196,235,93,235,42,234,151,
233,205,237,36,239,174,239,69,239,193,237,178,239,91,241,211,242,109,241,217,243,251,246,54,248,33,249,210,251,135,251,161,248,172,241,237,235,7,237,213,242,19,246,93,244,2,250,235,1,217,
4,59,3,238,0,147,0,91,254,232,254,105,0,215,2,144,5,44,11,182,15,5,16,71,17,175,12,180,3,217,248,58,242,219,243,217,255,209,12,73,20,210,20,190,14,121,7,17,1,249,
252,72,249,56,245,82,237,63,230,170,226,249,228,198,235,66,246,170,252,45,251,253,249,184,248,221,241,95,238,138,240,68,240,131,238,96,234,230,229,28,230,25,233,155,240,218,247,79,252,193,
253,73,251,63,248,169,249,79,251,213,253,24,1,172,4,181,6,172,7,78,7,81,8,178,6,155,2,144,251,190,248,216,252,93,8,156,18,253,17,21,11,41,2,99,254,177,253,90,2,199,
1,153,0,88,0,85,1,138,3,134,3,231,0,135,253,64,254,221,5,184,17,105,24,102,23,61,21,174,15,253,7,88,5,18,3,190,3,236,7,209,16,168,21,181,25,15,26,227,28,166,
33,129,34,56,34,186,34,13,31,229,24,64,17,238,11,223,11,55,16,117,21,176,22,196,19,187,10,141,2,104,2,160,4,228,6,252,10,20,14,10,13,25,9,52,4,141,255,15,254,171,
254,110,4,222,8,195,9,121,8,142,8,141,8,41,7,31,6,93,5,144,5,7,2,15,254,192,252,39,253,250,253,41,255,213,253,124,248,86,246,121,246,161,247,20,250,62,250,132,246,46,
242,49,241,2,242,174,243,167,250,25,253,114,251,152,247,65,243,48,241,78,242,62,239,134,233,12,227,179,221,181,218,188,220,120,223,96,227,154,227,72,227,249,227,80,229,142,233,183,233,56,
225,161,217,117,212,56,213,182,221,173,229,254,229,181,224,123,221,108,222,94,223,139,224,226,226,196,229,7,234,208,240,68,246,29,250,45,253,90,250,24,247,14,243,106,241,236,240,113,242,63,
243,149,242,172,244,218,245,224,248,195,251,182,255,77,4,161,3,201,0,244,255,15,1,204,255,228,254,77,254,3,255,32,2,215,1,160,1,73,1,150,1,48,3,240,7,190,10,210,8,56,
2,48,250,111,245,0,247,87,252,11,1,218,3,198,5,80,7,83,8,193,7,140,7,126,8,84,11,13,16,110,18,84,18,95,16,235,9,23,1,192,249,205,245,208,244,101,248,57,255,205,
4,188,3,247,255,63,249,154,246,161,248,220,250,137,251,47,253,144,254,164,255,71,0,112,1,204,4,77,10,43,13,76,11,97,5,225,2,251,0,177,254,224,254,12,4,89,8,3,10,28,
9,215,6,22,5,238,6,57,8,98,10,226,11,57,9,187,9,242,12,75,13,208,14,89,15,103,15,76,14,101,14,11,14,207,9,159,3,222,2,40,10,148,18,2,25,79,30,68,33,42,
36,148,37,92,36,107,33,50,28,147,29,218,32,237,37,248,42,69,42,188,38,98,35,49,38,212,44,213,48,105,51,203,52,89,51,194,49,55,48,8,49,175,50,193,51,13,53,157,52,237,
44,25,38,230,35,131,36,54,37,84,35,28,30,54,25,66,24,41,25,102,24,50,28,53,32,234,31,93,32,183,32,209,32,6,35,21,40,82,39,9,37,14,36,251,34,99,30,31,27,116,
21,92,17,162,13,42,15,7,17,205,16,91,15,51,13,54,13,111,10,184,8,86,3,99,0,5,0,251,255,180,0,70,4,203,7,205,9,140,12,149,12,19,12,254,10,75,6,66,0,107,
253,58,252,164,251,186,249,221,248,33,250,31,253,159,3,117,10,144,9,166,2,128,249,222,240,213,239,254,240,0,247,13,253,229,0,74,255,103,255,117,4,37,9,107,12,140,16,59,17,212,
13,193,11,13,16,125,16,47,13,237,8,13,4,251,2,220,6,224,9,90,10,22,8,82,6,186,5,39,8,139,14,149,17,137,14,49,13,20,10,160,9,95,5,249,2,68,254,214,0,70,
8,124,15,1,18,33,19,74,18,28,21,184,20,131,15,216,7,168,255,179,250,205,254,37,9,154,17,81,18,31,18,192,17,185,19,232,18,249,14,206,12,136,14,129,19,43,25,56,31,183,
34,186,37,69,37,131,34,216,31,130,26,96,22,24,19,152,14,95,13,210,16,204,17,131,17,185,17,24,17,164,16,145,16,237,19,60,23,210,18,33,11,59,4,162,4,66,5,82,9,106,
13,140,12,123,7,124,3,33,2,133,255,15,3,131,3,118,255,85,252,170,250,215,247,38,247,231,244,227,245,11,250,142,252,37,253,121,252,73,248,51,246,98,243,240,240,197,239,227,241,157,
243,116,242,222,244,109,242,110,242,191,239,45,237,100,234,169,236,167,237,47,233,233,230,100,228,134,221,199,216,73,213,132,218,70,225,208,226,89,222,146,214,42,207,31,208,247,210,202,213,25,
219,172,219,152,218,214,215,215,209,214,205,11,202,229,202,68,206,28,206,24,206,166,207,160,210,113,214,228,213,158,212,63,209,252,209,119,214,166,220,146,225,206,225,193,227,208,229,63,237,196,
244,117,246,62,246,155,245,249,245,110,244,241,241,226,237,65,236,251,232,230,230,192,231,33,234,184,235,184,238,164,244,196,248,132,248,105,246,180,240,213,235,76,234,222,233,12,239,121,242,172,
248,194,255,247,1,148,2,35,5,171,2,188,251,22,246,25,240,13,236,161,230,78,225,98,225,118,226,136,228,9,227,208,231,31,240,29,250,71,255,114,254,2,253,0,248,105,242,39,234,132,
225,209,221,216,219,225,220,114,222,108,222,240,224,76,225,253,226,42,229,227,230,103,230,18,227,134,227,253,226,77,225,116,224,64,225,88,225,198,228,166,230,214,229,167,226,22,225,180,224,67,
225,254,222,147,221,91,223,73,225,79,228,228,228,86,231,102,236,247,238,59,238,42,238,6,242,42,244,212,249,33,251,228,251,50,253,42,253,222,251,247,249,54,248,181,241,108,235,188,225,141,
226,171,232,210,239,19,242,216,243,251,249,87,253,98,3,187,5,79,1,45,254,142,1,72,3,154,7,134,9,102,10,176,11,95,13,241,13,105,14,198,15,32,17,189,17,184,18,55,21,33,
22,82,22,71,22,30,26,240,27,101,26,72,27,217,23,253,28,251,31,113,34,243,33,97,29,110,28,220,30,117,32,41,32,237,29,188,21,159,10,68,4,36,9,215,16,21,23,59,27,211,
27,175,22,35,15,93,12,220,8,148,6,101,6,29,8,154,10,243,13,103,15,162,9,56,3,12,254,126,251,111,253,137,2,111,3,156,254,248,247,179,247,166,248,235,251,38,251,200,250,38,
247,73,247,133,249,220,252,211,4,216,6,68,9,207,10,217,8,135,0,168,247,105,238,34,235,239,240,41,246,47,250,229,251,124,247,52,245,177,239,218,236,39,241,102,246,81,250,51,249,113,
245,180,242,175,241,74,244,145,248,88,255,182,5,217,7,62,10,146,12,26,12,246,12,17,12,207,10,99,7,218,7,131,7,131,4,49,1,37,0,51,3,98,5,69,8,157,8,69,8,84,
11,181,15,237,16,157,19,77,21,6,24,117,25,169,26,239,22,148,16,79,10,75,9,125,15,227,20,237,25,53,28,145,28,231,24,181,22,187,19,164,17,184,18,93,19,185,22,240,22,110,
23,112,20,255,15,252,10,188,10,29,13,159,17,188,22,126,25,76,23,40,21,255,20,69,25,160,29,41,28,252,22,205,15,41,10,229,5,164,5,131,5,232,10,142,16,122,21,19,22,217,
18,146,12,200,5,31,2,234,2,68,5,176,8,145,9,226,11,231,18,232,21,216,19,241,16,192,12,53,12,139,14,29,15,18,14,88,10,177,3,228,255,187,252,1,249,204,249,59,255,34,
9,139,19,86,24,48,21,26,15,247,5,26,4,7,7,190,12,153,11,97,5,113,253,2,250,184,253,123,2,234,3,59,3,97,0,26,255,55,254,35,255,2,255,169,255,169,1,155,0,130,
252,54,247,149,244,90,246,236,250,208,252,89,252,186,254,234,253,227,254,218,254,241,1,230,1,143,255,22,249,4,246,220,246,114,247,241,250,173,253,204,0,43,2,127,1,123,254,195,249,73,
247,14,248,148,250,153,251,159,252,61,2,230,7,200,13,120,12,233,9,9,6,68,0,207,252,234,250,158,250,231,249,38,250,180,249,160,252,126,253,22,254,70,254,90,253,49,252,47,254,31,
255,125,252,47,249,88,246,9,241,19,234,130,230,16,232,43,230,248,225,68,223,170,220,136,221,177,224,102,226,78,225,34,222,110,221,254,219,85,222,93,224,45,221,30,216,3,213,181,208,33,
209,42,211,184,214,111,221,138,226,220,225,26,223,197,218,171,218,5,218,45,219,42,220,161,223,8,226,219,227,21,224,6,220,180,220,139,222,60,225,52,233,37,240,122,240,130,235,143,231,251,
229,109,232,103,235,93,237,167,235,139,235,72,234,25,233,49,230,184,226,196,224,196,225,33,229,170,232,196,235,29,236,243,231,48,231,163,232,141,234,10,235,228,235,63,235,92,234,187,235,72,
236,177,239,233,243,147,247,206,250,145,248,40,245,203,244,159,244,43,242,194,237,77,239,55,244,223,245,52,244,206,241,72,242,209,242,89,245,81,250,163,255,15,1,74,0,96,254,205,251,30,
248,81,250,156,252,104,249,118,245,39,245,178,249,247,0,226,4,227,2,2,252,88,249,71,248,113,251,65,254,11,1,69,1,239,3,189,1,201,253,50,251,162,252,251,255,226,255,63,0,128,
1,140,0,241,0,175,254,131,248,167,240,203,236,252,238,201,246,175,248,191,249,16,250,205,249,105,250,30,251,118,249,147,246,118,243,166,241,192,241,245,243,75,246,105,249,185,252,229,255,208,
254,137,252,253,252,239,251,169,249,19,247,145,242,11,239,207,241,82,248,201,250,75,247,199,245,230,248,52,1,119,1,127,254,232,250,95,252,172,254,215,3,105,5,47,2,73,255,30,254,184,
251,23,250,41,249,32,251,152,254,101,255,157,2,77,5,225,3,168,1,69,255,200,255,179,1,129,3,217,3,183,2,39,255,45,252,158,250,36,251,68,252,208,255,25,6,74,12,78,16,91,
17,135,13,221,11,31,14,165,19,253,22,17,24,113,20,195,17,108,17,227,19,196,21,224,22,51,23,101,23,117,25,84,25,172,18,156,8,151,3,63,4,88,10,203,16,109,20,50,22,45,
24,227,23,248,17,81,15,32,13,245,15,66,23,251,30,129,32,91,26,157,18,19,15,220,14,213,16,223,17,41,19,128,23,208,33,187,40,214,44,217,42,238,39,138,36,10,38,172,40,62,
41,236,38,121,37,112,41,47,49,147,52,154,54,159,54,241,53,132,55,5,57,30,59,99,59,131,54,253,47,145,47,10,50,177,50,22,45,87,37,116,32,199,35,215,41,26,43,49,40,210,
37,241,37,240,37,168,38,141,37,69,34,143,33,180,34,27,39,53,38,141,35,81,33,253,33,162,38,177,39,208,39,25,35,104,29,197,25,177,25,252,25,90,21,53,19,29,20,20,27,53,
32,217,33,240,28,8,22,211,20,150,21,206,17,65,13,221,8,209,8,206,14,189,19,224,20,82,17,224,11,71,9,170,8,214,10,193,14,10,22,100,26,125,29,123,27,173,23,177,20,38,
26,234,35,112,40,18,39,238,30,207,22,46,17,198,16,86,14,96,11,45,8,62,8,231,8,46,9,176,8,207,5,83,3,85,255,25,249,211,243,11,244,102,247,174,252,144,0,163,5,155,
6,38,3,70,254,159,251,187,252,67,0,7,2,209,0,130,254,177,252,42,253,171,249,212,246,253,241,73,240,76,241,253,244,220,251,220,255,106,0,8,251,133,243,168,241,53,241,178,238,4,
235,114,228,156,229,54,235,85,239,127,239,72,240,164,243,17,246,72,246,145,245,220,239,174,236,22,239,73,244,207,244,125,244,38,241,186,237,142,236,73,238,177,236,189,233,157,230,67,232,229,
235,110,241,104,241,252,237,41,237,39,236,93,237,232,239,65,240,41,239,163,235,40,228,72,227,97,226,37,227,247,228,1,224,63,218,25,216,194,217,217,221,33,225,185,223,71,219,48,212,192,
207,163,207,124,208,18,209,36,210,222,209,88,206,164,203,221,201,60,208,49,218,205,223,74,225,228,223,111,220,169,216,140,219,48,220,239,220,41,220,171,220,243,220,56,217,38,214,130,212,140,
214,82,219,66,228,253,230,21,232,199,231,19,230,184,231,121,229,100,232,77,234,12,238,162,244,8,249,247,248,143,251,137,249,144,245,69,240,76,235,8,239,182,245,210,253,213,1,30,1,87,
252,53,249,210,248,144,254,236,6,221,8,73,6,136,3,145,5,53,8,202,11,33,15,25,18,189,16,223,16,58,16,170,14,71,14,46,13,209,16,28,21,89,23,156,22,50,19,58,17,140,
13,11,14,62,16,109,15,57,10,59,4,66,254,124,251,17,252,56,251,252,248,47,243,38,240,215,235,134,234,249,232,152,236,65,244,216,246,128,244,83,244,177,244,110,251,153,247,131,235,169,
232,108,227,4,218,154,219,100,220,203,215,59,216,151,214,222,216,223,225,124,224,174,221,213,219,182,220,105,223,67,217,200,214,195,210,246,214,226,215,87,218,47,225,237,228,8,228,9,232,74,
234,151,230,191,227,3,225,26,214,255,216,6,228,165,230,224,232,76,236,150,239,124,246,201,253,109,1,53,254,27,253,192,251,22,248,43,248,94,244,240,241,103,239,113,241,54,240,148,247,206,
251,39,246,89,243,245,243,157,239,197,247,198,0,199,2,3,7,155,9,39,13,131,13,248,7,110,8,104,0,123,1,242,2,205,6,109,5,151,6,254,10,225,15,190,11,248,14,127,13,175,
13,87,11,181,17,42,19,179,21,168,18,18,16,35,8,139,4,163,8,218,9,24,12,52,16,107,17,210,22,140,20,86,20,157,13,190,4,21,255,98,248,94,249,149,250,201,253,4,253,135,
4,97,1,164,3,53,3,145,254,125,243,163,245,51,242,115,244,77,245,251,251,40,250,38,252,57,251,176,252,244,246,233,254,182,249,138,252,229,251,187,250,207,248,1,247,76,243,27,241,245,
238,251,237,144,236,213,235,80,232,60,233,207,227,191,231,11,234,220,236,241,234,88,233,210,228,191,228,193,223,37,228,154,227,103,230,31,235,189,239,242,243,124,245,18,251,23,250,161,245,190,
248,11,249,194,247,139,250,191,2,33,2,7,2,18,0,44,255,215,6,85,11,58,16,185,11,28,14,17,14,182,14,112,15,67,20,229,15,163,16,13,19,64,15,125,17,210,22,124,24,250,
28,86,31,166,31,253,34,100,36,148,33,236,34,129,30,215,29,82,28,13,31,106,30,93,25,184,29,129,29,229,36,82,46,88,47,21,40,219,38,43,39,135,42,173,46,149,49,86,49,170,
47,114,50,246,47,72,50,99,57,83,56,158,57,231,61,176,57,235,52,178,56,183,48,175,44,200,45,164,44,51,40,26,43,82,39,253,37,45,35,184,31,40,29,87,28,203,26,76,26,76,
23,23,20,248,16,49,14,45,10,205,5,204,4,232,11,224,12,175,12,57,11,36,2,17,254,95,3,134,7,195,6,163,6,16,2,10,0,254,253,145,252,110,0,186,254,107,1,127,0,161,
5,214,2,138,255,91,253,245,246,230,245,82,249,139,252,86,250,242,247,93,242,125,234,240,225,215,230,104,231,236,228,158,235,79,243,85,248,112,251,84,251,179,251,110,250,160,254,116,246,95,
240,183,237,247,242,102,247,36,248,184,252,213,253,71,8,60,7,215,4,61,1,27,250,224,243,142,248,237,253,37,254,254,0,93,4,44,8,111,7,46,6,129,1,215,4,30,5,248,4,178,
254,198,255,44,254,204,3,165,5,97,6,209,7,42,4,174,251,176,244,182,247,179,247,245,250,184,254,12,254,120,250,199,254,242,5,84,4,177,4,204,2,51,250,221,246,183,249,232,250,225,
250,24,250,237,245,244,245,134,243,85,244,170,245,62,246,156,249,132,248,204,250,211,242,101,240,137,240,182,239,57,240,14,243,66,243,74,235,209,231,129,226,128,226,154,231,238,238,248,240,186,
246,163,248,1,249,34,244,240,242,247,242,173,245,146,246,41,243,112,242,101,245,200,245,88,246,26,250,232,250,134,253,1,7,226,9,60,12,110,14,111,16,97,13,240,14,41,16,231,17,6,
18,200,23,205,23,88,26,217,28,95,24,85,21,202,22,10,26,154,32,141,36,219,32,253,33,247,34,50,29,160,25,174,29,118,30,177,28,104,33,1,37,192,34,119,35,57,36,152,30,119,
29,54,33,7,37,71,34,232,34,104,32,90,29,72,27,192,25,144,27,58,32,207,36,181,39,94,39,101,36,234,30,224,26,122,25,249,25,67,31,182,35,37,37,63,38,89,37,46,35,94,
33,251,34,158,35,27,36,98,37,207,40,206,35,118,33,119,25,18,18,22,14,172,14,156,12,87,12,73,13,44,16,123,25,191,28,191,29,51,32,138,30,58,25,74,17,214,12,93,3,152,
5,79,6,244,7,162,9,37,11,202,9,159,10,5,13,152,10,243,4,237,253,169,247,20,247,192,248,67,246,15,238,255,238,22,239,192,240,219,245,186,248,162,243,14,240,143,234,255,226,10,
224,206,225,3,226,148,223,9,222,128,220,2,218,235,221,204,223,215,221,56,223,49,222,118,221,138,223,167,224,114,221,162,217,206,209,169,203,222,202,140,202,69,205,0,203,207,203,54,202,76,
199,111,201,56,201,231,207,224,208,0,211,143,201,193,206,145,200,157,201,253,198,91,203,87,203,144,205,238,204,148,202,116,212,39,211,135,221,170,220,103,225,50,228,152,219,225,220,222,210,28,
216,112,211,133,210,54,210,245,208,139,213,175,209,94,220,160,217,29,215,147,214,0,209,244,210,36,212,248,220,199,220,59,226,122,235,252,233,19,238,34,234,79,233,148,227,194,224,89,224,73,
224,35,230,223,229,82,235,155,235,157,231,202,231,122,232,45,241,34,245,227,255,35,254,203,249,143,243,170,239,85,244,255,248,80,3,84,4,222,6,116,6,71,6,72,3,200,255,202,254,166,
250,84,251,232,254,159,10,126,18,42,24,207,18,96,16,231,9,152,4,77,1,114,7,204,10,185,14,160,16,184,10,22,12,131,14,216,17,43,13,230,5,86,2,151,254,134,2,15,6,53,
4,239,3,37,6,74,2,3,0,48,252,26,248,74,251,155,253,60,254,84,255,10,253,13,246,176,240,180,242,130,240,9,242,105,241,205,239,61,239,190,241,57,244,55,251,184,253,40,249,89,
247,213,247,85,245,233,248,173,252,220,249,83,251,119,254,100,252,148,250,132,247,229,244,160,244,94,249,108,248,102,247,51,246,201,243,247,244,9,245,235,246,196,249,179,253,102,0,77,0,217,
1,248,252,146,252,179,250,164,253,24,3,25,8,104,9,10,8,234,5,218,1,95,0,68,2,140,7,1,13,88,14,93,12,44,10,225,12,47,15,151,19,241,19,203,17,26,17,58,13,23,
15,253,18,184,25,10,28,3,35,116,38,17,37,122,38,130,37,150,35,69,35,111,35,33,30,139,33,243,37,92,38,131,40,222,38,51,40,7,42,246,46,38,47,113,45,186,46,46,41,171,
43,189,41,80,39,148,36,76,36,241,35,0,36,242,39,194,39,244,44,167,49,239,45,77,43,60,40,34,34,149,32,237,37,52,37,82,38,55,35,133,37,75,37,52,39,195,40,52,39,34,
38,56,35,59,33,198,32,58,30,103,28,241,28,201,28,134,24,187,30,111,31,125,39,21,38,72,34,125,30,67,32,208,31,190,27,222,19,93,16,198,11,160,13,42,19,236,20,65,15,12,
16,252,21,53,29,183,17,247,11,169,12,208,14,51,7,69,4,238,5,168,7,46,10,253,13,68,24,241,23,28,22,137,20,225,18,99,14,233,12,87,5,238,255,252,255,245,5,111,5,253,
3,174,7,59,12,98,6,243,3,52,3,229,7,202,11,139,14,123,13,127,20,212,13,155,12,49,18,144,20,166,22,7,23,141,23,20,24,237,26,169,31,153,29,228,25,228,20,122,19,241,
14,86,12,105,10,85,10,165,12,238,4,94,4,153,3,192,7,239,9,198,7,40,4,136,1,179,255,102,0,54,1,87,250,18,3,36,7,70,2,159,249,52,246,122,250,91,252,184,254,51,
242,49,243,207,248,201,250,213,239,180,243,72,249,31,252,0,254,140,244,115,239,103,240,84,231,36,228,169,223,4,217,109,221,131,228,243,225,170,228,83,238,108,240,102,231,10,225,20,233,132,
231,127,222,111,229,16,241,249,243,154,238,54,227,3,220,229,217,229,219,238,228,20,232,71,235,254,241,134,243,75,232,172,229,47,232,31,237,159,234,70,236,179,232,219,220,34,220,129,220,221,
216,208,212,157,204,3,207,85,214,101,215,132,216,43,228,251,226,39,224,166,220,195,210,11,208,53,205,232,205,214,211,220,214,31,213,204,221,5,225,238,224,89,227,145,229,117,234,191,231,67,
227,188,220,181,220,156,225,13,240,167,242,254,236,116,236,28,242,227,248,165,243,15,235,185,234,93,234,67,234,189,240,176,246,106,249,134,254,185,4,196,6,248,5,84,3,195,6,253,2,130,
246,243,236,175,237,72,232,218,214,9,210,218,219,11,230,221,236,13,245,45,255,103,7,72,8,104,254,60,248,222,239,102,235,204,232,86,230,180,232,47,244,94,250,30,252,117,0,237,253,179,
250,214,246,95,253,129,1,228,0,163,250,38,247,86,241,124,235,61,232,132,238,78,240,216,238,203,236,144,234,217,236,237,244,149,250,231,0,198,7,91,12,41,11,83,10,212,6,149,4,32,
0,105,0,160,250,43,247,143,244,62,247,86,2,3,9,203,0,20,251,174,252,149,255,99,4,0,6,83,6,196,6,31,3,153,252,73,250,18,253,204,252,218,250,170,246,97,248,167,252,160,
252,235,250,38,246,19,245,249,241,31,245,51,248,179,248,151,248,108,248,158,252,19,0,41,254,55,249,178,248,148,254,106,3,83,10,217,16,56,17,12,16,110,14,102,21,192,29,151,31,216,
32,106,32,72,25,191,19,65,19,32,22,43,33,134,34,22,35,48,33,111,30,61,28,63,31,101,36,17,37,217,26,48,17,136,16,146,20,203,32,41,32,232,31,173,37,223,37,70,35,132,
38,19,40,64,34,90,30,1,33,27,33,5,30,56,25,126,26,150,25,214,26,63,22,196,14,176,16,180,14,216,19,226,15,122,12,78,17,101,18,156,14,152,15,225,25,227,26,191,23,69,
18,86,17,88,9,248,251,103,245,160,243,43,245,177,244,214,239,232,238,56,246,35,243,248,241,127,243,137,248,94,250,229,245,62,246,223,245,203,241,47,238,249,240,13,238,53,240,59,236,233,
238,120,242,11,241,90,237,73,239,24,240,72,242,50,241,137,240,85,245,203,249,210,253,160,249,180,244,189,242,160,240,116,236,183,243,208,251,163,254,212,2,21,9,25,16,2,16,203,14,113,
15,202,17,111,17,88,19,57,15,44,9,229,5,201,254,126,2,170,5,238,13,184,15,185,10,216,3,216,4,173,8,199,10,156,14,239,12,43,7,86,255,218,255,137,255,141,253,178,249,188,
247,63,244,51,244,136,251,53,255,225,2,235,2,107,1,30,2,245,254,159,254,116,249,98,241,42,239,150,237,38,233,108,231,157,235,29,239,133,239,85,235,83,237,143,243,232,247,171,247,6,
237,69,227,184,227,209,230,83,232,113,232,186,229,37,225,173,226,54,231,28,238,212,234,67,233,235,232,161,232,234,232,111,233,34,236,111,240,117,235,82,234,100,239,67,239,248,241,229,243,54,
246,70,243,236,245,221,247,79,243,71,237,195,235,100,239,83,240,214,240,90,243,58,244,128,248,142,246,94,247,85,247,145,242,242,236,108,234,241,231,40,237,143,238,205,240,223,250,94,255,34,
255,73,255,217,0,126,4,3,0,95,251,163,252,225,255,202,252,12,250,231,245,83,241,137,239,1,240,181,243,85,247,23,249,202,248,196,245,148,246,127,252,152,3,169,5,178,253,12,240,180,
236,127,243,57,249,220,243,149,233,57,233,253,241,1,243,162,240,251,241,80,236,57,236,89,238,24,244,156,244,106,238,154,230,163,225,38,230,207,241,80,251,140,248,122,248,154,251,142,1,4,
4,229,6,143,17,88,22,10,22,77,16,101,11,230,8,129,7,168,7,4,4,77,250,223,246,87,255,144,10,215,11,72,11,0,10,34,13,92,13,10,11,108,11,248,13,118,8,117,3,78,
4,120,13,64,19,221,16,227,18,238,18,247,17,175,9,124,3,47,5,238,11,101,14,36,19,135,29,21,32,192,22,199,12,249,15,103,23,181,27,188,22,86,21,13,28,168,33,81,37,160,
36,72,37,108,31,232,32,48,42,55,45,214,39,137,30,64,28,133,32,240,31,154,24,131,19,167,22,58,29,137,32,129,31,49,31,242,24,148,23,122,22,22,23,149,24,143,26,163,31,42,
33,41,25,137,13,21,17,53,21,140,19,78,16,12,11,28,14,166,15,181,18,23,15,49,13,48,15,167,18,212,14,153,7,228,0,250,250,72,246,2,237,212,240,97,240,152,239,226,242,176,
240,220,239,114,239,211,244,189,247,125,245,166,234,34,229,221,235,91,239,67,240,35,235,205,233,255,226,160,220,242,219,148,231,227,238,29,241,118,242,17,245,170,245,240,243,161,239,57,244,64,
249,199,254,28,5,90,4,197,255,7,251,160,242,192,237,160,237,46,241,173,245,7,251,2,254,57,254,14,252,17,1,68,4,143,3,179,0,201,254,103,2,37,5,96,1,82,6,48,14,26,
17,122,16,69,15,219,20,4,23,206,25,242,26,107,31,172,32,148,27,105,25,138,24,74,20,228,17,22,21,89,20,16,23,103,25,15,20,14,15,47,11,54,14,114,15,92,21,101,22,102,
23,56,19,15,12,25,11,53,17,63,21,253,22,131,27,209,22,230,14,110,17,255,25,79,34,88,34,13,35,120,28,255,23,168,18,23,14,233,14,9,20,83,27,13,31,90,33,161,27,219,
24,80,24,92,32,207,34,132,29,68,27,238,33,24,34,159,29,206,27,60,30,142,34,197,30,60,21,118,14,109,10,213,10,180,14,130,18,82,18,217,17,190,17,120,16,167,16,228,19,122,
19,103,14,101,17,66,18,135,11,188,12,100,18,147,22,7,20,232,10,134,2,11,7,169,13,41,16,62,20,40,17,150,11,247,10,166,13,217,11,93,12,146,14,153,7,171,8,51,10,101,
4,253,253,149,247,0,243,217,249,223,0,15,2,90,3,171,5,106,9,59,1,243,250,181,248,69,253,194,253,237,252,115,0,117,254,128,249,134,247,90,252,73,252,122,248,249,247,107,251,144,
2,23,10,100,17,45,17,116,13,91,9,135,8,147,5,39,4,31,3,114,251,221,246,13,248,107,253,9,249,38,244,104,243,99,253,21,3,219,3,103,5,84,6,4,3,102,243,67,236,134,
238,8,238,205,237,143,239,166,239,99,239,189,240,179,239,2,247,80,253,101,251,78,244,169,237,108,231,230,230,103,231,228,228,31,229,162,229,110,225,75,222,233,221,192,217,253,212,116,212,112,
212,105,217,77,219,193,218,131,218,200,220,29,216,216,212,61,216,182,218,39,220,170,222,240,223,16,228,209,224,140,223,90,227,149,232,105,230,95,224,0,228,30,233,235,236,127,242,3,246,22,
244,100,245,164,250,74,249,6,250,27,243,184,239,228,242,231,253,251,253,220,1,133,4,170,12,20,9,130,6,141,6,200,8,101,5,48,10,228,22,64,19,186,11,206,9,130,9,26,5,135,
1,117,253,87,253,41,7,252,11,129,14,29,248,176,240,133,250,24,250,3,4,195,248,176,251,173,240,17,9,174,255,105,11,129,248,55,234,149,231,20,239,230,238,160,231,197,231,107,229,135,
243,221,252,46,247,140,250,18,248,246,240,252,251,43,245,21,222,25,227,127,235,175,241,170,233,7,228,237,222,91,232,117,221,143,241,134,228,41,222,139,235,151,248,157,228,205,245,159,248,168,
240,238,238,89,0,255,248,7,246,3,215,50,243,177,229,229,232,161,226,221,230,97,246,240,255,73,233,255,4,136,5,25,13,126,251,83,8,182,251,37,10,80,255,84,4,238,9,45,0,197,
249,10,254,93,235,98,4,173,245,62,9,20,10,247,12,99,247,80,252,202,247,77,251,253,245,124,238,23,246,46,242,11,226,188,240,233,227,97,235,129,233,183,235,194,224,127,236,88,236,213,
246,8,229,117,234,48,234,13,244,184,229,232,240,117,244,230,231,24,237,179,239,12,222,228,219,237,228,245,223,45,234,175,226,136,220,85,228,121,229,24,227,187,227,145,217,157,220,35,219,4,
207,252,209,228,209,82,210,92,221,27,226,185,210,79,239,98,228,166,216,224,232,93,234,87,243,229,215,204,229,185,240,28,224,245,247,75,245,219,230,117,239,32,246,213,240,226,252,76,231,115,
239,90,252,158,4,176,6,48,0,120,240,213,2,77,242,180,247,112,255,157,2,19,243,105,0,49,245,254,244,111,2,132,254,37,14,168,4,191,3,194,12,202,18,28,8,225,15,223,252,166,
2,7,15,115,255,193,6,162,10,97,9,99,10,97,13,38,11,126,35,64,24,61,19,99,13,90,0,68,5,174,12,165,4,151,10,155,18,157,10,181,5,32,15,49,11,109,17,41,1,117,
15,28,13,139,17,217,19,50,26,49,11,109,27,185,18,151,25,107,18,132,12,16,23,116,22,213,20,232,32,203,12,119,29,104,24,174,29,81,25,111,30,111,28,147,39,11,40,252,42,169,
40,231,40,209,33,51,48,254,40,246,32,53,27,184,14,0,14,4,40,80,47,58,47,103,25,27,30,84,37,42,36,159,44,95,42,94,33,237,34,123,40,18,34,123,37,151,48,22,51,100,
61,108,45,165,46,243,60,146,50,45,33,190,27,88,19,129,25,220,28,67,22,21,40,216,32,14,42,139,34,136,40,178,19,30,21,229,24,245,30,89,11,211,3,95,12,72,8,241,13,61,
13,153,8,129,26,111,20,166,22,22,7,250,14,137,16,192,28,138,5,73,245,109,245,216,17,226,4,145,5,152,0,91,17,145,24,162,23,148,14,239,32,162,30,92,26,67,10,34,30,133,
30,111,37,94,26,141,11,39,18,29,22,108,16,55,20,93,22,168,8,198,17,3,21,214,20,68,32,125,2,190,8,20,14,176,31,216,18,65,5,76,24,222,23,242,24,3,251,0,6,239,
250,166,253,254,251,218,12,163,18,61,243,44,2,241,21,200,35,146,14,157,253,20,8,79,14,110,19,77,24,66,8,42,247,142,6,241,1,105,247,209,252,239,1,93,4,187,240,35,233,156,
236,235,227,204,243,110,245,73,248,88,235,153,239,215,208,192,215,18,222,138,242,144,226,174,217,5,219,45,233,166,231,51,248,69,236,249,246,124,6,34,255,183,252,77,246,72,252,99,233,59,
233,24,229,229,238,110,227,167,212,78,212,97,218,0,195,76,206,189,224,149,249,76,234,48,240,114,218,24,238,161,242,161,251,27,238,18,239,170,221,242,205,220,196,177,213,232,231,30,226,196,
198,15,232,26,4,190,3,141,243,20,236,44,232,28,236,10,229,60,225,222,221,128,216,234,202,132,219,239,214,194,226,196,246,65,253,162,1,7,246,41,197,92,207,234,218,6,244,133,244,91,
222,183,210,64,209,115,218,18,231,53,1,142,254,22,0,245,225,55,227,137,249,55,237,112,223,156,220,14,211,93,226,49,230,16,240,71,230,67,244,26,2,231,10,87,23,120,18,152,241,243,
241,72,235,211,5,158,239,102,246,66,251,208,246,214,16,220,23,41,32,67,29,225,27,100,22,236,25,38,18,140,244,76,241,169,243,164,250,8,5,240,5,128,24,226,9,199,11,26,22,42,
55,157,32,175,27,99,23,189,27,64,12,167,2,158,37,87,47,128,34,90,20,171,12,169,9,215,28,5,24,169,16,93,24,231,24,34,36,55,27,158,33,153,7,149,250,43,249,222,10,53,
33,251,4,82,245,77,18,108,39,21,15,34,245,9,3,132,251,24,8,119,234,237,231,82,234,29,249,146,10,135,7,85,5,153,16,251,17,77,8,107,15,237,11,135,244,177,227,160,11,12,
18,100,8,201,5,73,38,148,40,5,30,54,50,70,18,48,9,255,3,29,4,76,17,77,255,130,245,141,246,194,3,88,0,148,250,188,3,69,247,95,3,73,12,185,28,218,12,120,10,107,
253,108,243,217,12,28,11,112,9,154,4,14,9,144,4,68,19,169,7,34,18,229,17,78,3,160,248,75,254,232,14,53,255,46,251,225,237,190,3,252,21,171,24,18,10,225,249,10,3,93,
254,61,23,214,12,225,4,192,243,10,232,122,246,91,244,202,246,196,0,174,27,180,27,166,10,160,249,241,4,184,251,245,240,250,230,146,232,195,243,33,244,176,235,160,240,135,254,33,241,175,
232,33,10,71,18,246,12,218,232,223,244,154,252,90,5,117,253,200,2,128,19,124,5,52,9,65,250,183,23,196,26,250,3,115,236,121,228,184,213,201,224,185,234,170,231,41,235,227,247,49,
248,151,237,182,237,23,249,51,0,175,254,159,244,100,249,119,238,219,247,195,247,99,250,24,234,92,211,83,230,136,245,36,242,204,231,69,218,127,226,80,250,171,3,219,230,3,220,94,207,194,
221,39,234,121,235,211,241,16,249,227,245,194,230,181,230,82,228,134,216,177,224,249,225,224,229,95,226,198,221,121,221,204,223,122,240,114,239,127,238,176,241,137,239,241,237,5,227,116,228,8,
251,52,237,128,226,116,231,148,236,186,225,175,217,221,237,188,235,18,4,36,15,205,18,188,21,163,22,160,9,172,242,221,246,225,255,129,252,49,227,90,223,171,230,235,248,61,254,228,0,100,
16,188,20,209,13,102,254,149,250,234,1,90,9,114,21,24,20,129,20,151,24,59,34,140,20,37,25,165,30,143,21,28,18,72,20,134,32,20,32,105,46,169,41,188,50,174,56,73,47,18,
32,153,22,131,23,143,12,87,12,241,8,26,5,230,18,6,12,35,5,169,8,11,26,161,39,185,30,178,11,112,5,78,254,201,239,157,239,160,255,113,14,11,20,77,33,235,31,99,26,129,
11,101,6,140,6,205,2,79,1,122,253,88,4,181,4,36,10,97,23,36,24,7,37,17,44,106,42,105,11,140,0,209,243,182,3,163,30,29,39,69,37,105,24,46,25,13,18,50,9,147,
10,236,24,18,26,31,33,162,14,147,18,48,11,120,255,210,11,70,31,75,38,152,28,83,15,220,0,249,254,224,5,105,11,172,16,50,15,91,10,250,15,118,15,1,25,212,35,72,36,69,
29,169,35,193,29,90,5,186,249,54,253,11,6,28,15,200,26,118,27,186,17,178,5,187,2,84,4,7,12,254,3,131,253,124,252,160,247,231,253,208,252,196,10,30,14,28,17,102,16,186,
11,241,253,36,248,137,249,199,2,29,14,173,19,129,14,27,8,96,248,156,255,130,6,244,11,150,19,240,25,158,19,89,5,95,6,252,0,61,1,109,1,3,4,157,3,255,252,52,253,143,
4,90,11,235,0,140,6,204,0,7,255,186,235,16,237,56,240,165,247,176,253,137,249,181,245,255,237,102,236,170,223,31,220,164,222,255,229,75,225,84,227,188,245,174,241,155,242,179,246,190,
248,152,2,70,247,65,243,11,229,183,230,247,236,254,249,41,8,29,16,90,7,56,251,129,239,86,219,217,213,209,208,96,217,163,226,95,248,40,249,151,243,243,233,180,237,223,242,5,238,6,
245,113,232,230,233,3,225,203,232,135,228,10,238,63,254,64,246,135,239,23,244,16,253,159,246,54,240,65,237,47,239,106,239,231,234,83,233,170,239,102,239,26,238,236,246,189,253,177,245,86,
236,92,223,224,222,97,228,9,236,199,236,88,240,93,241,38,237,158,238,64,234,243,239,99,233,20,239,56,236,9,245,36,251,174,239,56,240,145,246,164,1,24,248,100,244,40,229,177,224,15,
223,175,235,100,2,213,20,19,31,23,27,226,20,202,18,19,9,237,1,212,0,135,13,36,10,198,11,186,6,107,255,37,1,1,6,1,15,37,18,6,29,141,13,223,1,110,252,206,6,33,
8,146,12,146,4,35,0,55,6,230,6,206,6,248,252,73,248,101,249,12,249,202,241,121,238,157,247,159,244,219,250,5,247,185,250,114,246,201,229,227,212,5,207,133,208,12,211,210,217,124,
224,161,224,1,221,231,213,102,211,157,215,231,220,84,218,162,213,4,209,193,216,174,221,80,231,135,240,54,241,101,0,234,251,176,7,95,254,175,255,8,244,248,245,249,255,16,3,47,255,122,
247,73,244,125,239,20,236,14,238,35,247,91,245,251,250,70,254,15,3,42,1,113,0,160,251,60,242,56,245,224,245,72,245,29,238,193,231,113,235,119,237,117,248,115,250,20,243,154,240,61,
237,240,254,197,247,120,252,115,249,147,247,6,244,48,249,98,4,239,254,216,13,196,10,34,22,168,15,146,18,112,22,50,32,149,30,77,27,240,28,206,19,153,22,231,21,228,26,181,20,49,
20,64,22,207,20,96,29,23,23,73,31,44,15,209,19,209,25,50,30,175,25,179,22,10,31,77,13,200,15,92,8,193,27,166,25,249,20,187,13,114,7,227,18,26,13,104,26,254,10,1,
9,167,4,60,8,30,13,175,15,10,19,130,6,209,7,117,1,33,14,87,0,220,1,23,2,220,6,2,10,209,8,110,15,203,7,143,10,72,5,241,8,58,11,89,13,222,9,208,251,82,
247,79,241,116,248,30,250,144,0,175,255,243,254,128,3,135,5,171,4,241,253,173,2,85,6,137,5,157,8,239,3,32,9,16,12,198,16,249,17,232,22,38,19,19,15,145,19,192,12,4,
14,82,9,105,17,233,16,44,27,201,27,180,27,69,28,228,20,30,23,53,12,161,13,179,5,140,9,69,5,67,1,234,0,179,249,82,6,26,3,169,10,92,4,3,5,146,3,54,6,144,
6,228,5,211,15,222,11,117,15,242,11,95,21,148,13,188,18,43,15,83,14,48,11,237,253,41,5,11,6,58,16,87,8,162,3,59,1,66,0,190,13,29,17,67,28,231,29,62,35,135,
31,226,23,20,20,135,10,69,11,199,8,28,13,212,15,134,20,166,22,242,20,238,28,156,24,88,23,225,7,82,8,188,13,252,26,100,19,192,12,155,20,209,25,255,31,114,22,145,16,115,
11,13,19,152,22,30,22,104,23,151,18,130,12,126,7,94,8,73,3,79,2,33,5,164,9,198,15,54,14,163,9,250,3,149,250,21,241,2,242,114,238,228,238,55,247,155,246,147,248,184,
251,82,252,36,252,118,248,75,254,167,252,68,0,242,6,24,20,170,21,23,5,179,249,221,234,25,232,22,238,47,254,200,17,4,29,56,27,90,20,201,12,111,10,217,1,80,248,47,247,170,
241,224,4,93,13,202,14,137,11,214,11,64,7,225,9,228,19,191,9,32,11,57,0,2,10,186,1,113,248,120,241,254,243,224,238,192,241,91,2,191,10,125,7,146,7,103,4,17,254,175,
251,169,251,152,251,65,9,240,8,249,12,20,4,216,255,23,249,151,248,254,246,25,237,75,240,168,238,44,240,50,247,129,247,50,251,120,240,42,252,75,249,213,4,178,1,76,253,163,248,87,
240,69,232,202,233,135,244,176,248,55,1,183,253,123,248,115,246,60,251,50,243,112,235,201,225,174,215,147,228,130,215,227,214,104,201,5,222,126,219,231,221,90,225,30,218,69,220,54,210,20,
231,157,227,89,252,186,220,140,248,229,243,9,248,130,231,23,1,76,247,217,2,29,243,65,241,142,9,98,2,149,21,63,0,149,30,241,239,230,4,79,233,233,10,182,236,250,13,191,244,179,
7,93,255,141,18,220,13,215,17,231,21,60,18,216,1,121,243,122,242,94,29,31,244,8,35,192,27,167,29,235,11,149,29,74,3,136,244,62,249,7,240,78,246,159,251,77,237,70,15,157,
22,196,4,2,238,26,4,17,24,7,1,54,13,190,6,200,255,172,250,1,0,19,239,87,4,139,221,51,223,238,236,116,228,198,229,176,225,205,232,182,230,97,252,213,246,249,3,95,219,44,
246,73,225,220,0,65,218,46,224,9,238,164,241,49,237,208,235,135,225,227,216,129,230,114,232,111,250,35,243,225,251,102,241,117,240,160,237,88,230,207,242,157,1,232,249,31,255,155,246,137,
231,80,238,44,245,14,236,227,242,98,228,125,249,175,236,174,237,255,215,129,230,139,221,12,6,93,224,73,244,215,225,26,242,200,231,161,241,230,227,179,1,154,233,173,246,225,215,66,204,83,
239,106,248,16,252,26,237,59,244,14,241,141,12,138,252,103,13,104,251,210,19,147,7,53,11,69,1,22,11,185,11,80,248,234,239,153,6,205,247,115,19,111,6,94,35,225,18,41,32,142,
12,106,22,185,22,189,21,71,20,119,21,252,34,87,35,76,41,222,34,121,26,109,13,184,15,158,12,44,22,191,21,173,10,25,2,101,9,100,10,31,8,215,16,152,15,148,26,142,20,53,
18,176,13,62,23,201,30,86,10,144,11,247,7,86,19,159,26,189,25,40,27,160,29,221,27,190,28,43,28,160,30,190,24,112,22,82,26,208,16,126,20,160,30,24,15,155,22,222,19,149,
16,248,13,232,31,251,24,203,36,13,26,171,22,191,23,127,20,158,18,218,9,34,22,101,18,249,42,53,42,18,45,86,48,60,34,139,29,183,20,37,255,244,0,133,246,84,252,137,245,221,
247,135,253,58,0,72,12,211,7,187,250,39,250,138,2,170,255,21,6,36,255,147,253,187,248,61,242,16,243,171,235,247,239,181,249,12,248,216,250,159,242,167,243,250,247,52,241,98,245,221,
238,106,250,119,235,224,245,44,231,116,229,109,233,47,246,237,252,116,253,84,253,197,235,158,240,98,233,141,241,146,244,81,244,30,252,41,254,77,16,245,2,150,26,9,15,214,14,135,11,197,
255,65,5,60,252,107,253,21,245,100,245,201,238,114,246,16,233,213,229,75,233,16,229,205,233,233,214,70,222,154,220,142,227,224,223,230,234,170,235,80,234,55,237,211,248,149,242,251,247,217,
238,239,240,170,238,195,232,152,232,180,223,49,217,180,215,225,218,238,219,91,235,45,239,224,254,188,245,161,4,218,3,124,247,8,238,115,233,39,233,136,221,117,226,162,219,76,226,204,231,107,
243,232,244,163,246,151,253,56,251,188,0,111,248,246,249,32,234,171,232,147,229,59,240,177,250,150,247,127,251,98,250,69,249,11,248,197,254,2,251,207,1,132,1,109,2,24,4,185,1,53,
4,175,1,47,14,114,15,141,16,86,13,207,14,230,5,54,5,217,6,72,11,56,16,80,8,78,10,86,6,126,13,46,17,22,20,133,17,253,11,89,13,95,6,107,6,135,6,50,9,225,
1,199,2,29,3,47,13,119,16,158,10,162,11,140,16,229,16,13,20,120,26,70,29,0,34,169,29,186,20,148,7,20,4,163,253,7,7,23,12,61,11,64,12,221,4,210,4,121,5,192,
0,79,250,146,248,74,2,22,13,84,29,8,31,209,19,98,4,144,254,93,241,107,243,153,242,88,252,61,2,145,4,50,254,102,248,203,247,193,250,222,1,172,4,58,253,162,240,19,240,58,
234,98,231,178,222,243,223,10,225,40,227,60,236,254,239,68,249,184,254,64,2,248,249,23,252,250,251,242,243,176,232,30,224,212,220,42,224,108,227,97,231,238,237,176,246,57,0,87,0,214,
2,150,253,246,247,218,239,241,233,173,236,177,238,48,229,98,232,159,232,94,235,107,229,239,236,171,233,89,236,216,230,228,234,226,235,250,240,36,247,182,244,220,248,130,246,24,246,26,241,230,
234,182,233,129,241,18,246,157,248,206,248,164,240,97,229,91,224,220,220,155,224,33,233,110,247,172,1,15,8,116,9,75,8,13,254,100,238,173,238,240,234,28,224,124,218,216,226,230,238,164,
254,197,12,186,20,43,25,21,30,118,29,221,29,228,15,56,13,188,10,12,3,15,1,84,1,0,0,50,245,120,253,3,4,229,10,43,0,244,255,25,248,241,252,53,0,141,6,222,4,195,
255,168,2,78,6,242,6,152,5,77,7,163,5,10,255,253,251,7,251,246,255,172,255,96,8,209,3,101,1,46,254,20,253,42,252,80,252,208,0,3,255,170,253,251,250,92,241,95,238,202,
233,238,237,180,247,83,248,31,248,40,248,51,249,74,250,170,250,251,252,155,254,138,0,221,7,184,3,164,0,15,251,187,248,190,246,203,254,241,7,96,0,165,255,77,3,187,15,47,9,18,
10,110,10,20,14,108,10,36,4,88,6,54,3,16,0,63,1,117,2,152,4,192,5,35,14,98,20,236,28,113,29,10,25,92,14,60,11,195,0,223,252,179,252,83,254,48,5,102,5,14,
7,219,11,28,17,143,19,194,17,39,27,212,25,105,23,165,15,12,10,231,13,218,22,248,23,229,18,48,17,71,20,93,21,1,15,225,19,155,16,115,17,143,17,153,14,112,17,220,15,81,
12,40,9,135,11,59,15,121,18,173,17,104,10,83,12,96,7,9,4,175,252,240,253,76,254,233,255,134,252,209,250,111,0,138,2,246,10,4,10,192,8,95,8,88,253,248,251,6,249,107,
249,37,241,192,235,222,235,243,247,136,246,144,252,183,1,249,1,102,1,62,250,213,246,217,241,191,244,193,249,76,0,242,7,106,15,133,16,243,13,30,5,62,254,244,248,153,241,86,241,25,
250,80,250,149,252,234,1,86,12,235,14,93,12,0,9,250,0,199,252,64,250,182,251,78,0,228,0,187,6,137,4,190,1,214,250,121,245,42,247,60,1,57,9,124,17,124,16,61,15,247,
16,68,15,245,18,38,20,215,19,24,14,158,13,239,11,119,8,17,11,26,14,204,18,6,15,118,10,174,5,13,252,137,245,175,241,154,247,36,248,205,253,186,255,141,6,210,5,95,5,228,
1,231,251,60,253,191,250,123,252,1,245,230,245,242,251,59,1,242,2,1,9,193,20,102,21,1,18,104,10,208,3,3,3,3,8,141,14,65,16,41,25,114,36,63,46,182,47,149,35,244,
21,70,5,163,0,162,2,202,12,154,16,152,27,141,32,170,36,175,36,115,35,189,26,217,17,253,17,126,14,191,14,168,11,207,13,237,14,76,19,245,23,241,22,208,25,60,23,58,28,173,
27,150,31,199,26,221,26,228,23,247,26,40,37,188,36,121,34,214,32,210,33,14,30,36,25,14,25,254,24,76,23,214,27,221,29,108,29,242,27,51,30,141,29,197,25,45,23,136,26,176,
26,254,19,124,14,24,17,227,21,203,26,98,31,85,33,56,36,106,37,8,35,44,27,12,23,200,19,235,12,78,10,5,13,237,18,51,23,71,21,75,24,138,25,189,25,156,21,173,19,37,
13,231,11,128,14,218,13,44,10,254,12,19,17,69,14,57,17,187,18,31,18,98,13,250,10,26,16,120,14,8,20,95,18,0,14,223,3,251,9,133,14,118,19,211,16,154,14,207,17,25,
10,139,10,154,18,212,17,149,18,235,19,241,16,102,8,234,2,207,255,193,253,234,251,112,1,39,9,1,8,109,7,66,1,172,250,210,243,189,244,91,247,1,249,5,254,64,1,112,10,56,
11,112,11,197,3,240,249,42,242,213,239,236,236,229,232,39,231,154,230,240,233,154,236,175,237,111,238,162,239,12,245,167,253,227,255,22,1,224,255,203,246,238,244,117,244,221,248,104,249,67,
250,234,250,60,252,250,250,47,250,49,249,24,253,161,253,179,254,159,249,73,247,108,248,242,1,187,8,69,17,70,21,227,21,49,14,10,7,16,2,33,253,42,255,55,5,216,11,1,15,209,
16,231,13,66,11,32,10,243,16,110,12,52,7,137,1,200,255,70,1,230,255,216,1,75,5,0,7,153,9,93,8,31,5,185,4,226,7,196,7,157,2,88,250,158,242,131,238,48,234,86,
232,246,233,247,235,216,239,47,244,211,240,212,229,247,222,83,222,106,221,222,221,210,223,142,227,239,227,14,233,188,229,128,231,165,231,197,234,149,229,23,222,72,213,209,208,192,208,146,211,252,
211,115,212,2,207,115,207,219,211,47,221,113,225,224,227,59,228,233,224,211,221,192,213,225,207,98,199,72,199,97,200,19,200,8,206,139,210,6,213,166,215,95,217,91,219,21,218,244,214,223,
217,206,217,187,219,206,219,191,215,203,215,0,215,135,217,68,217,44,215,22,219,175,220,230,224,134,228,149,227,13,222,157,222,137,225,45,232,157,233,49,236,250,240,16,235,56,230,219,223,219,
225,187,228,138,235,149,242,53,241,254,236,246,237,35,242,36,238,131,233,21,234,137,240,69,245,203,247,52,248,147,247,63,251,71,253,169,1,244,1,62,3,159,4,117,1,90,250,51,245,159,
242,142,243,216,244,206,246,216,248,45,5,75,6,86,9,140,8,131,10,172,10,195,8,229,249,97,251,5,249,40,248,123,247,211,241,31,240,20,245,19,247,46,255,193,243,212,242,23,249,73,
249,244,246,31,252,0,247,39,244,158,241,1,243,255,252,87,3,148,1,50,4,124,7,41,5,126,8,156,14,14,11,37,7,214,7,214,4,199,2,130,254,112,255,57,252,101,253,218,250,189,
247,19,250,62,254,28,252,207,249,103,247,138,243,122,249,100,252,189,252,139,4,44,14,55,19,68,28,109,35,95,26,33,22,239,14,234,8,175,5,26,12,16,14,14,17,36,17,198,11,104,
8,99,6,135,7,109,4,51,10,120,4,107,1,108,1,110,253,127,251,122,253,110,253,248,0,100,4,164,255,19,1,57,254,130,249,114,246,229,241,229,239,187,241,51,245,47,251,212,248,103,
246,74,251,130,245,153,251,207,255,120,255,221,251,38,246,174,246,134,252,4,5,186,6,113,7,221,254,63,245,34,249,205,242,11,238,180,235,183,238,83,240,97,235,167,243,117,247,158,255,80,
254,128,4,86,4,207,7,186,248,181,248,15,251,15,251,146,252,229,246,152,239,207,237,207,241,90,232,20,237,169,239,207,245,156,241,102,243,235,245,4,250,171,240,115,242,152,242,34,243,241,
254,86,254,190,1,246,13,56,4,252,9,128,246,39,255,223,238,113,249,78,231,48,252,33,248,98,2,3,241,92,250,30,239,114,7,236,238,197,3,15,225,46,233,113,223,171,233,124,222,234,
229,177,226,108,245,35,238,160,248,73,251,51,246,149,245,98,236,255,228,127,223,214,240,193,236,99,246,230,243,53,239,25,238,255,241,64,236,182,254,170,235,42,5,87,231,107,236,142,253,63,
244,126,240,222,244,11,247,18,6,241,242,189,250,203,209,82,15,122,216,79,25,149,228,73,17,255,246,231,11,82,251,33,15,4,11,68,26,106,244,237,12,120,233,175,249,195,242,76,238,160,
19,246,242,101,43,91,243,33,17,42,243,43,27,42,5,216,24,252,250,248,4,102,236,45,245,188,240,88,233,199,247,138,3,76,8,86,247,30,26,237,0,173,9,55,4,252,253,101,35,149,
234,19,52,94,247,237,38,196,244,174,32,30,237,12,15,226,254,83,13,183,3,255,1,139,12,9,27,162,27,86,34,93,40,222,34,2,53,192,41,168,35,189,0,28,24,41,254,183,6,67,
4,193,26,79,36,100,23,222,44,138,22,152,39,172,12,70,26,175,30,134,27,4,22,37,29,38,37,31,41,187,44,202,36,171,40,142,39,153,52,102,38,21,47,109,27,85,35,12,7,50,
29,208,19,174,10,173,11,140,26,82,24,189,36,224,38,27,35,170,46,179,27,201,26,40,2,79,4,43,238,14,21,203,29,54,45,113,39,189,39,67,30,101,29,146,37,222,20,20,32,25,
21,51,25,154,26,250,13,204,31,177,32,246,44,60,38,175,40,139,35,160,21,25,21,87,254,6,12,247,249,124,8,74,250,105,23,71,26,134,40,189,44,214,24,94,31,174,24,26,21,146,
13,57,20,93,21,46,34,101,32,224,16,118,7,252,12,228,16,125,22,225,17,142,18,248,20,41,36,221,37,86,40,164,23,26,21,77,14,123,14,218,7,28,13,115,9,151,14,112,24,232,
25,101,13,68,246,78,242,123,2,154,14,238,22,156,25,197,20,44,28,83,27,113,19,174,9,151,14,212,16,6,29,34,16,2,2,78,248,149,252,131,11,114,1,163,17,146,1,118,22,99,
7,128,12,234,5,128,21,1,12,204,17,107,11,16,11,243,253,110,2,188,1,217,7,221,0,33,255,147,252,23,252,253,4,177,243,181,253,16,240,235,246,156,245,168,253,183,246,158,255,254,
249,41,245,188,239,107,236,188,0,12,251,252,7,173,255,246,255,44,253,231,245,5,247,169,246,5,9,171,1,216,2,130,237,229,245,204,242,4,247,231,243,141,242,218,5,170,0,178,7,120,
246,109,247,78,232,148,240,63,237,133,240,2,1,145,5,153,2,4,248,112,252,124,252,45,255,85,2,74,4,166,13,95,5,178,1,172,250,255,245,99,247,178,246,159,243,212,243,159,253,88,
5,39,14,134,3,48,1,190,251,111,249,75,253,242,253,133,252,81,5,98,6,227,15,150,23,247,22,242,14,81,10,107,3,93,249,34,245,140,239,176,244,211,244,101,254,229,4,37,7,134,
4,79,7,183,4,213,5,132,255,75,247,161,245,251,241,21,248,25,0,212,0,230,249,25,0,35,254,17,255,23,1,35,253,204,252,18,246,119,236,47,239,171,236,110,238,13,234,123,233,73,
233,200,233,9,237,99,228,231,237,17,220,13,230,251,218,123,234,152,224,4,231,146,233,250,228,137,228,126,216,65,220,233,210,109,215,113,203,185,207,39,211,238,213,169,226,81,216,210,215,161,
214,133,222,70,221,14,215,125,223,54,220,150,217,44,213,212,214,158,219,152,218,197,224,58,225,7,225,48,223,226,222,7,217,74,219,25,223,61,225,191,228,49,234,169,233,213,235,190,230,131,
235,161,228,9,235,208,235,217,237,8,236,112,227,20,239,151,239,59,251,83,248,169,6,151,1,99,0,148,253,119,246,224,246,205,240,127,251,254,245,75,7,79,1,136,244,242,238,63,242,63,
247,232,240,220,249,96,253,30,1,104,252,52,245,98,240,205,237,108,248,151,244,253,249,38,252,176,251,53,1,210,4,135,9,206,11,118,18,68,15,116,22,172,24,133,15,40,16,210,7,44,
10,192,0,182,5,17,6,217,6,114,6,43,9,176,3,164,250,85,252,81,254,48,3,74,8,156,10,67,12,150,10,150,14,36,9,226,7,230,5,163,4,99,4,221,253,247,253,129,252,154,
254,244,253,75,6,26,13,169,14,196,9,180,3,106,2,85,252,235,253,40,1,73,0,77,5,227,6,214,15,58,12,154,24,59,24,60,29,158,25,76,25,201,24,136,13,246,14,82,4,188,
6,50,254,60,0,225,4,9,10,106,15,53,17,130,22,174,13,28,24,240,23,103,15,170,8,164,8,103,9,107,9,254,8,183,4,18,10,41,14,166,17,141,14,247,11,0,9,189,7,7,
12,98,17,16,18,159,19,7,16,252,12,207,12,160,12,141,6,23,1,208,5,174,0,237,1,142,249,80,255,96,250,232,250,192,253,159,6,22,18,212,21,202,25,104,17,226,11,149,6,205,
3,210,254,228,252,129,5,162,9,115,13,124,8,102,9,54,10,176,14,239,11,219,7,98,4,200,1,140,255,139,251,131,246,251,252,11,253,225,254,249,253,89,249,94,251,36,2,220,5,253,
3,209,4,54,251,117,248,141,237,173,237,93,242,218,247,169,250,59,250,22,0,226,245,155,242,48,236,77,237,38,240,46,241,199,248,147,249,211,4,187,3,63,3,6,253,10,255,211,244,103,
239,108,237,252,232,103,232,104,235,42,241,244,238,0,241,96,247,189,252,91,1,85,3,223,6,204,7,104,3,81,255,132,246,207,247,84,243,186,252,42,3,137,5,130,6,48,2,79,1,67,
254,178,2,19,251,134,253,86,249,23,253,195,0,241,255,176,2,129,3,218,8,36,5,87,3,52,249,25,246,151,242,80,248,91,253,201,0,84,13,229,17,205,19,90,14,110,11,119,8,250,
6,147,3,4,0,217,252,37,251,95,0,133,5,217,3,147,0,132,255,210,253,69,255,125,254,189,251,121,250,126,253,117,0,68,2,163,252,156,248,136,245,87,249,95,250,194,251,124,1,55,
11,4,14,42,11,161,3,92,0,204,255,176,255,28,2,48,5,97,14,120,13,133,16,127,19,176,14,190,14,87,10,6,11,250,9,46,13,170,14,246,14,237,18,47,20,248,23,80,24,221,
30,215,23,33,27,117,16,68,18,181,9,182,6,169,6,61,7,232,6,244,9,2,19,223,13,91,13,158,10,40,9,183,5,17,3,191,7,182,10,166,14,158,13,150,21,165,23,145,29,89,
27,38,23,103,19,223,21,79,25,27,20,118,20,29,19,78,24,89,15,17,21,127,20,248,19,234,11,247,10,249,11,66,12,129,9,146,254,112,251,73,240,168,240,77,243,239,252,5,253,195,
6,210,4,166,0,65,255,149,252,173,254,2,254,202,6,95,255,27,8,190,4,197,3,193,254,17,254,98,255,25,254,233,3,42,255,203,255,237,246,47,244,122,236,194,235,187,231,121,235,94,
236,133,233,52,236,66,240,36,247,85,245,159,241,91,232,27,223,36,223,255,219,231,223,242,224,192,232,98,229,243,234,42,239,217,244,240,238,24,232,227,226,98,223,189,219,96,217,133,221,123,
219,221,227,251,227,33,232,71,229,65,231,123,228,70,229,32,228,233,224,134,226,113,220,202,216,172,213,104,217,136,220,16,225,88,225,4,224,166,223,34,221,219,224,11,225,173,232,136,233,131,
240,36,237,230,231,7,228,101,231,247,232,242,229,166,237,7,236,0,235,200,222,117,220,6,217,254,215,101,214,243,212,62,212,86,214,91,223,197,226,129,228,254,225,134,224,21,225,77,227,235,
227,94,222,154,225,107,227,97,237,235,235,202,243,243,242,55,239,65,236,117,233,249,237,176,239,10,244,129,239,1,241,240,233,251,239,171,242,33,247,16,253,226,254,19,2,155,1,182,3,167,
3,138,8,52,7,177,8,17,7,55,1,42,2,13,2,8,3,211,255,130,6,21,7,238,12,169,7,53,3,2,255,214,255,195,4,132,8,93,14,102,19,227,18,236,12,69,16,172,11,46,
13,13,13,89,12,83,9,192,7,69,7,2,7,63,10,40,6,45,7,24,1,3,254,16,254,140,250,64,249,221,248,188,251,69,251,214,255,90,254,188,255,66,255,19,252,209,249,214,248,205,
243,115,240,12,247,164,246,223,255,16,254,222,5,235,254,72,1,67,252,174,246,96,245,205,246,53,246,59,249,175,255,49,0,85,253,82,255,215,245,110,245,156,241,18,246,33,241,215,249,221,
243,220,243,46,237,130,235,202,240,117,239,134,0,87,253,20,13,92,2,169,5,81,251,161,255,46,245,226,246,159,241,208,0,238,254,204,9,237,7,110,20,231,11,90,15,182,6,236,2,15,
0,0,246,125,244,154,243,180,250,79,252,219,255,222,0,31,8,159,17,191,21,169,19,55,17,94,13,0,13,175,6,79,12,146,9,154,12,33,6,109,14,52,13,117,22,108,25,16,30,54,
36,159,38,116,42,255,38,147,32,191,26,238,27,193,27,72,31,126,30,116,28,7,32,147,30,119,33,15,36,15,44,48,48,17,53,251,49,36,47,26,45,131,43,63,49,87,53,253,57,42,
56,11,59,9,60,96,60,230,58,169,53,19,47,51,46,104,51,138,46,156,51,227,54,189,59,182,60,186,59,20,55,184,50,216,50,167,45,171,45,75,39,85,42,128,46,45,52,10,53,206,
54,143,55,51,54,229,49,216,48,17,47,237,44,204,42,207,39,120,37,123,41,137,40,31,40,178,40,192,37,202,39,164,44,246,42,76,46,180,50,199,47,87,44,114,42,112,35,147,32,135,
28,132,25,4,23,156,20,212,19,65,14,22,11,70,3,201,2,242,255,80,1,110,4,142,10,41,9,221,5,92,2,159,250,142,244,76,242,90,242,252,242,148,242,36,243,209,239,61,241,212,
243,94,251,115,250,11,249,103,247,33,240,10,235,33,231,144,234,69,238,237,248,29,248,66,251,148,246,70,238,34,231,57,226,63,225,65,222,103,224,4,220,146,217,47,213,179,214,40,216,243,
216,67,221,121,222,251,226,63,228,201,227,168,225,90,226,195,225,69,226,90,226,184,223,194,226,1,227,99,228,211,227,234,227,86,233,250,234,103,236,164,230,135,230,24,223,244,223,255,224,222,
227,69,232,60,234,0,236,34,234,208,238,80,237,36,237,222,236,178,241,247,240,53,241,68,243,215,243,15,246,182,241,152,237,107,235,195,233,246,230,6,235,69,242,190,245,192,247,195,246,222,
246,49,250,105,252,104,252,169,253,133,1,35,0,220,1,180,0,69,255,232,253,62,252,85,251,128,254,15,1,185,1,220,2,159,1,227,1,95,2,81,1,3,249,146,243,13,243,175,237,35,
236,186,238,156,242,67,250,33,253,232,253,182,249,196,247,150,241,121,240,198,237,224,238,44,244,143,246,81,255,213,254,109,0,89,255,150,0,123,0,144,6,171,1,50,5,81,0,8,1,195,
254,159,7,186,0,90,2,6,245,151,253,229,242,118,249,124,240,70,0,23,250,89,2,114,245,86,0,220,246,240,255,227,248,249,2,184,255,128,10,25,5,252,9,179,7,116,11,123,15,220,
1,33,10,39,10,220,22,26,18,103,19,233,15,206,23,54,23,106,23,225,22,79,28,224,22,9,22,22,18,206,23,171,25,211,29,121,17,115,22,192,19,244,26,181,20,116,24,97,23,53,
27,23,22,106,21,218,25,179,26,38,27,132,21,1,23,233,19,163,26,233,21,202,18,129,16,19,15,84,13,249,7,203,9,199,6,215,10,11,8,251,9,228,12,13,14,219,4,128,255,130,
251,123,253,56,251,141,250,101,249,54,4,180,10,48,4,107,7,92,2,147,5,230,0,105,255,224,253,114,253,245,247,22,238,120,243,151,243,48,253,59,245,226,241,12,244,178,244,71,249,122,
251,136,250,25,255,191,248,47,240,230,242,173,239,129,240,162,243,202,243,175,240,105,243,17,249,92,0,163,255,176,6,48,7,188,254,29,252,128,254,49,1,104,4,192,7,36,8,34,3,188,
255,117,248,37,243,17,244,253,246,182,250,151,254,195,249,212,244,155,247,49,247,44,246,63,245,141,243,204,242,187,245,189,243,155,244,55,241,109,238,43,237,240,229,79,225,166,226,0,227,20,
224,202,237,92,242,236,240,235,237,158,239,23,234,43,230,156,232,179,230,86,231,133,228,19,235,211,236,32,236,128,241,114,236,40,240,44,234,76,230,79,230,226,238,120,243,178,245,53,249,122,
251,54,249,247,236,8,234,41,232,170,234,225,235,119,241,230,240,68,243,140,239,196,234,34,229,73,231,211,230,64,230,129,234,175,239,8,239,168,242,177,246,101,244,153,236,95,238,142,235,223,
241,104,248,33,246,247,241,131,242,223,241,144,247,71,252,230,1,144,0,70,255,90,245,97,249,218,245,240,248,45,247,217,249,183,251,238,254,240,0,53,2,140,9,229,16,193,16,180,20,63,
19,165,12,157,10,177,8,162,6,131,6,217,8,107,5,51,4,192,2,245,1,233,255,171,4,193,4,228,6,112,3,71,2,55,8,22,13,242,10,208,13,236,7,92,6,238,6,98,8,106,
12,6,11,139,10,187,3,63,1,231,0,213,8,87,7,238,7,170,6,206,1,44,4,182,10,198,12,227,16,41,16,50,16,40,13,129,11,255,10,13,11,23,12,174,6,178,8,62,9,211,
17,35,17,20,19,153,11,254,7,28,6,32,3,90,253,216,252,71,249,49,247,125,246,215,243,212,243,189,243,112,241,48,238,10,238,185,235,9,240,168,244,232,242,149,238,31,241,6,245,174,
247,200,243,176,242,38,239,132,234,52,228,231,225,142,229,54,232,41,229,22,222,94,218,172,218,211,223,24,228,175,229,79,231,18,236,54,234,49,236,251,234,28,236,115,235,46,236,211,231,202,
225,156,224,32,229,151,230,2,233,206,235,59,236,8,236,32,237,95,236,22,235,73,234,15,235,246,237,87,234,89,234,212,235,82,237,91,235,106,235,193,231,172,231,122,232,29,236,246,240,20,
248,230,249,90,253,223,252,189,251,66,249,143,245,126,246,184,247,143,246,130,249,196,1,226,10,7,11,121,12,255,8,250,5,66,3,183,3,236,6,171,12,105,17,179,18,202,15,185,13,109,
14,59,13,48,13,220,11,19,10,22,11,34,12,147,15,142,19,0,24,166,28,136,29,111,25,101,20,90,20,50,17,124,16,94,19,36,24,181,25,74,20,176,13,184,6,132,5,75,9,100,
10,95,11,150,15,37,15,111,14,109,13,208,10,131,11,139,11,186,8,133,4,180,2,43,255,195,2,24,4,42,4,142,6,248,5,72,3,148,1,142,0,6,1,18,5,64,9,123,11,238,
12,123,8,4,4,201,253,39,251,178,247,44,248,119,248,160,249,136,245,126,243,21,245,226,249,50,251,148,254,150,255,96,253,117,249,231,246,138,247,17,241,117,235,76,234,121,233,103,230,28,
230,111,234,129,238,245,248,154,251,53,252,40,249,68,249,140,241,102,241,7,236,44,234,95,226,112,225,219,223,207,230,188,236,233,243,112,243,70,238,178,231,225,227,126,226,164,227,184,228,192,
226,158,227,133,227,25,229,14,232,34,237,147,237,255,235,139,237,205,237,90,238,242,236,69,236,80,233,109,233,219,234,99,236,229,235,156,239,167,243,166,242,236,246,100,248,223,252,203,249,70,
245,17,241,98,237,23,236,95,238,156,244,135,245,21,250,209,250,202,250,5,253,139,3,78,2,23,255,52,253,200,249,247,2,232,1,135,7,172,1,219,3,49,1,107,6,153,12,90,21,224,
18,74,14,165,7,209,10,123,14,157,18,192,21,89,24,27,21,224,19,147,13,5,14,60,11,228,17,181,11,130,15,18,13,232,15,211,16,97,22,77,18,76,15,220,15,238,14,115,19,158,
21,30,23,245,20,169,17,87,11,48,11,97,8,36,12,157,14,224,17,188,21,71,33,84,38,99,39,112,35,33,35,11,34,184,40,75,41,178,38,155,36,178,39,222,37,251,33,51,27,212,
25,71,31,151,37,0,40,54,36,216,32,186,29,163,26,100,28,29,27,12,32,25,31,246,33,65,36,180,36,89,38,148,38,70,42,148,39,155,39,174,34,33,32,167,29,108,32,47,36,165,
36,231,39,249,34,0,37,23,32,209,34,33,33,136,33,89,31,129,28,248,31,216,31,208,32,51,30,78,30,13,28,14,25,52,23,137,20,85,24,177,24,151,26,229,20,190,13,205,4,129,
255,140,251,159,255,188,7,65,10,239,17,241,22,228,24,209,19,230,17,225,15,229,10,76,7,252,0,192,5,138,6,22,7,113,4,201,4,194,7,46,10,52,15,203,12,238,14,150,12,38,
9,95,4,220,254,136,246,227,238,9,237,117,233,149,235,173,242,196,244,246,244,209,245,35,246,62,251,91,0,5,255,94,249,99,245,63,244,251,248,86,253,14,0,132,252,164,252,183,250,199,
253,198,1,254,1,145,2,123,254,93,250,75,252,75,1,166,1,234,1,113,1,6,1,1,255,111,250,42,251,146,251,33,251,159,246,174,243,47,243,80,243,88,247,222,249,208,248,101,245,157,
245,237,241,126,239,220,239,154,239,107,241,150,243,182,247,108,246,136,246,213,250,249,253,167,252,134,253,89,255,15,1,120,1,169,251,57,248,191,249,192,253,95,7,170,12,191,14,41,15,168,
14,208,9,29,11,163,10,66,8,73,13,175,13,122,8,96,13,142,12,149,9,223,6,10,255,166,252,63,253,27,3,197,9,8,14,154,12,68,11,200,9,236,7,87,7,196,8,165,14,138,
18,253,22,207,24,114,22,195,22,3,22,106,18,205,17,156,17,153,16,137,14,19,12,38,11,248,16,101,19,219,18,179,17,168,17,103,16,243,17,150,14,248,10,100,13,208,16,166,15,40,
16,255,14,117,12,29,8,151,6,117,5,201,2,230,0,164,255,251,0,5,2,41,2,151,5,184,2,115,252,30,250,85,248,16,246,195,247,252,246,200,248,163,251,215,0,142,2,129,4,226,
2,154,3,231,4,45,4,175,3,80,1,25,255,159,249,185,251,144,254,196,2,167,5,246,7,102,4,161,0,227,254,81,254,29,4,136,6,29,4,26,2,8,1,197,255,182,254,244,252,76,
249,66,246,108,243,7,238,131,232,66,234,237,237,170,241,19,247,111,250,202,250,87,247,251,240,194,235,4,234,149,233,210,235,158,236,69,233,215,233,229,236,23,238,225,234,247,234,47,230,182,
227,162,223,166,221,126,222,218,224,166,226,18,229,29,228,222,226,37,222,122,216,78,213,138,213,215,215,35,221,242,227,136,233,251,233,148,227,33,225,94,223,211,223,168,224,15,225,121,228,22,
229,226,224,145,221,142,222,173,224,81,223,13,223,224,220,187,223,152,229,110,238,203,244,110,250,252,251,86,252,156,252,197,250,94,250,207,248,174,248,32,245,20,244,242,237,122,238,185,242,219,
242,121,243,231,243,1,243,237,244,220,249,170,246,66,244,181,244,176,245,60,246,97,245,27,242,146,240,26,240,38,240,22,244,216,245,156,250,240,252,157,254,191,254,229,254,198,254,109,253,200,
255,175,2,75,5,98,7,17,12,251,15,220,14,192,10,110,6,26,6,8,7,33,12,130,13,166,11,124,8,85,8,188,9,198,7,209,8,172,10,101,14,47,15,126,15,96,12,186,11,237,
14,231,16,246,14,223,11,109,9,176,9,220,14,23,19,76,26,180,34,54,38,195,39,114,36,37,29,120,23,37,22,221,23,223,25,143,29,93,32,150,34,30,34,77,32,41,30,53,24,35,
20,37,20,209,20,185,22,185,23,242,21,157,21,154,24,94,20,120,14,186,11,1,10,94,4,4,6,253,8,147,5,247,6,92,7,245,9,174,25,183,32,79,21,29,19,14,21,32,4,102,
248,90,254,62,6,193,3,36,2,22,251,196,7,141,11,48,249,63,254,220,9,139,26,132,12,160,242,85,250,162,249,147,9,147,31,157,7,60,7,95,16,212,2,182,248,76,253,137,8,45,
249,248,244,125,4,84,14,145,254,85,0,181,249,190,235,156,251,202,245,243,250,102,10,146,15,51,255,20,237,43,240,28,13,191,25,43,1,131,8,211,254,240,227,76,213,185,222,176,244,34,
222,91,231,100,0,92,5,130,1,68,245,35,227,8,202,118,218,100,247,25,245,105,249,18,0,192,247,60,228,225,231,18,253,24,231,32,234,245,249,205,14,39,2,80,242,97,224,73,240,38,
234,250,213,166,216,84,204,11,228,58,250,179,226,37,232,171,246,75,237,72,219,200,204,133,226,50,251,185,236,165,248,167,5,3,208,60,205,233,234,236,225,141,240,94,245,147,242,24,250,118,
7,30,16,170,0,12,217,29,218,221,211,91,218,184,245,99,253,60,241,121,8,191,237,53,221,140,252,20,235,169,238,174,252,221,236,185,235,84,252,3,241,60,228,50,247,80,221,123,229,206,
254,186,26,122,255,85,3,93,4,113,226,182,210,42,2,186,253,179,231,159,9,79,4,216,251,111,24,149,232,230,234,74,255,240,251,85,250,143,25,245,19,194,21,116,21,125,24,178,225,189,
239,202,18,28,2,98,4,103,27,76,20,217,13,147,19,126,252,52,247,247,236,185,232,141,1,172,4,251,22,30,15,105,255,120,5,20,15,158,249,237,252,173,239,64,254,99,46,230,24,4,
19,98,6,75,242,179,10,194,11,175,28,120,29,60,41,19,32,254,7,172,14,232,0,158,240,255,208,222,0,250,4,134,8,155,18,213,15,5,5,29,12,217,254,101,225,202,224,14,244,92,
6,53,245,152,6,23,2,36,251,33,254,41,240,155,239,223,225,159,217,100,1,94,25,253,16,220,12,160,11,238,252,226,248,178,236,246,0,1,248,97,249,0,23,93,21,63,229,36,247,51,
237,130,204,175,207,141,236,82,237,113,252,56,238,9,234,91,248,62,241,98,242,201,238,101,240,241,235,165,253,83,5,223,247,98,215,91,221,198,217,192,202,63,207,116,232,28,226,37,238,167,
230,58,226,172,242,215,245,113,213,211,214,128,225,146,249,209,7,112,12,113,250,61,249,36,228,37,220,103,237,132,1,18,232,58,238,59,250,85,11,37,228,167,245,215,2,220,223,47,217,142,
219,223,208,185,241,183,252,223,4,169,221,173,220,219,220,175,233,233,217,33,248,123,0,69,13,198,6,87,224,206,12,214,2,68,224,157,239,189,237,197,252,6,1,51,244,166,253,33,5,11,
3,124,246,97,237,131,245,146,8,163,254,71,21,229,15,97,253,16,15,204,255,39,13,75,18,101,8,94,254,8,30,202,29,127,34,56,38,196,5,175,3,79,7,213,0,45,13,136,252,110,
5,139,7,72,23,94,11,188,244,255,236,73,4,28,18,17,24,255,33,90,9,147,30,52,42,167,2,199,6,254,9,252,24,237,29,131,27,16,38,76,21,2,9,208,24,145,37,76,51,152,
33,251,3,128,15,17,42,250,17,155,30,136,43,108,8,62,32,85,36,154,42,82,29,154,9,188,21,8,38,225,10,81,255,146,252,160,13,182,10,45,30,92,42,21,44,141,238,76,8,145,
49,41,12,162,0,123,19,122,38,3,53,139,13,228,11,157,18,80,31,27,17,231,27,86,14,46,14,100,10,25,250,87,33,106,3,91,1,143,244,5,241,76,23,244,3,45,246,131,254,244,
7,104,2,55,21,209,22,108,14,149,15,90,251,54,1,116,220,15,229,217,4,131,247,59,7,242,14,29,22,214,5,45,9,180,243,236,246,227,237,116,246,19,14,226,13,6,1,16,252,179,
247,21,3,37,24,199,12,90,8,199,1,176,250,38,23,253,17,247,234,152,251,185,250,63,10,6,28,125,253,127,3,55,0,4,252,214,245,127,252,69,0,75,4,177,245,72,5,215,10,155,
245,129,11,178,8,241,22,16,32,215,10,187,250,115,4,97,23,20,25,164,20,46,9,186,19,34,31,89,31,185,23,27,1,122,13,47,5,130,15,254,26,78,28,242,17,73,21,25,14,181,
18,121,35,84,1,50,18,44,24,107,23,51,32,48,9,112,8,10,19,37,33,154,7,247,22,72,12,86,38,29,18,93,11,39,8,84,5,221,23,70,27,203,23,93,32,212,24,54,4,234,
28,85,36,88,255,80,4,152,18,187,28,132,43,73,53,2,41,168,24,158,27,56,18,142,18,157,11,199,24,184,46,15,61,155,48,245,45,162,38,249,29,54,55,235,52,248,20,157,34,164,
35,50,8,3,9,31,22,45,35,141,12,247,9,23,18,122,19,68,17,178,43,58,47,236,31,151,23,33,35,122,39,104,16,52,10,200,18,162,18,192,1,142,28,205,51,198,16,133,19,0,
13,98,15,179,18,21,21,211,15,112,18,132,15,184,18,102,17,215,19,244,8,160,251,159,11,122,19,25,22,153,24,65,16,160,22,190,12,124,8,30,16,169,25,18,23,2,24,41,20,172,
10,11,252,144,250,211,26,175,11,146,8,7,25,169,35,81,36,252,13,211,3,109,253,183,2,252,253,223,11,206,11,39,15,235,19,205,10,120,10,152,17,241,2,29,5,235,3,68,0,35,
248,164,248,192,236,163,236,88,237,21,253,62,1,235,255,87,249,203,2,126,255,203,241,248,244,220,241,123,234,13,242,146,4,180,4,132,246,216,238,232,240,170,253,82,252,97,7,225,246,186,
232,70,240,194,3,190,255,222,4,142,235,233,241,92,248,101,237,162,234,193,233,45,243,196,244,123,252,1,255,161,242,182,250,30,212,5,215,125,226,86,247,184,245,193,243,227,241,81,237,167,
228,58,222,254,221,34,223,177,238,103,239,52,226,151,206,29,207,121,209,87,202,235,218,153,221,208,236,28,224,229,223,208,222,255,233,33,230,110,233,154,228,239,230,114,229,29,218,60,226,154,
226,85,230,37,211,140,201,48,208,119,225,38,221,31,215,232,225,254,218,142,215,73,212,81,218,14,218,199,202,231,204,241,207,91,211,241,205,77,203,53,208,67,212,72,217,81,227,111,210,28,
202,172,203,28,194,79,205,235,218,10,226,179,218,166,224,222,216,250,217,157,235,242,224,14,221,180,221,59,220,91,218,170,217,243,218,226,211,193,212,83,222,248,229,97,225,155,234,91,213,155,
217,84,228,119,218,203,221,202,224,131,217,235,218,99,231,54,228,100,235,167,235,67,217,41,234,235,240,24,238,99,229,233,215,8,230,118,234,238,241,106,253,52,254,162,245,14,238,203,250,201,
6,69,252,104,245,223,240,246,244,148,249,28,238,238,233,215,239,57,233,228,231,74,231,121,227,133,243,66,238,105,239,147,240,185,249,51,253,15,248,145,251,21,245,156,239,232,229,183,232,201,
237,157,237,55,236,126,245,12,255,25,249,35,1,128,240,180,240,201,240,65,248,104,2,240,251,126,250,55,4,165,1,11,251,39,248,39,251,165,253,159,4,11,4,91,18,55,12,141,252,57,
243,120,233,111,246,209,10,213,5,113,248,224,8,155,17,177,28,187,22,203,17,155,23,221,22,255,15,137,32,190,24,0,17,186,13,44,1,6,3,239,3,133,5,76,5,135,1,210,5,159,
5,144,16,113,23,61,21,96,13,77,0,44,254,251,2,187,242,145,248,10,8,155,8,117,3,226,252,139,6,45,255,65,255,115,13,64,23,62,29,220,32,147,27,243,16,169,17,192,16,96,
21,228,24,249,33,165,40,192,35,60,24,120,9,245,255,171,0,184,21,243,22,247,11,92,6,70,14,185,6,99,254,221,13,31,12,121,6,112,4,195,15,191,15,191,4,137,10,5,255,187,
254,10,10,224,3,21,8,241,5,129,7,73,4,133,2,169,13,90,25,136,15,131,13,173,17,177,20,87,26,99,20,113,6,29,252,151,249,202,11,32,16,10,11,28,25,233,28,105,6,248,
10,37,14,121,0,159,248,8,242,233,253,231,5,91,6,194,3,186,244,145,2,7,20,189,14,0,18,138,16,41,16,1,9,96,8,239,5,130,3,2,248,4,247,57,4,246,247,90,3,231,
5,54,12,74,17,140,17,67,30,2,24,83,238,143,235,33,232,227,224,98,241,109,6,90,5,118,9,135,5,225,251,40,3,154,254,242,6,202,7,23,249,106,0,137,252,206,238,194,233,234,
239,219,249,99,6,158,249,72,12,50,244,57,230,33,245,246,249,20,5,101,8,127,251,135,2,253,7,88,249,227,232,255,235,182,240,247,8,201,7,34,247,141,8,66,251,139,4,243,9,117,
3,233,12,164,5,97,241,37,243,144,234,52,244,47,251,36,243,9,0,254,12,138,248,80,12,116,0,58,241,240,241,93,237,4,229,1,238,110,228,75,235,22,254,173,248,226,14,194,17,159,
4,205,6,130,3,245,252,135,243,208,4,179,7,112,0,24,251,168,251,73,4,116,242,110,237,134,242,166,247,130,0,227,2,179,1,210,253,155,16,84,6,38,4,18,13,77,249,66,227,152,
226,15,242,12,3,213,9,168,10,154,14,239,17,109,3,108,11,235,14,207,15,101,255,154,237,23,252,144,255,169,250,54,7,50,20,199,26,39,27,110,28,247,26,40,32,211,18,49,255,135,
248,231,254,67,250,61,1,141,250,185,248,198,4,98,15,47,11,205,17,162,21,61,11,101,5,29,250,143,234,71,236,86,224,199,246,92,249,179,247,225,10,156,2,139,1,114,19,44,18,189,
13,230,15,93,246,128,250,166,3,239,248,37,242,63,235,31,2,69,15,229,16,205,11,7,7,232,21,144,18,0,25,171,21,78,22,105,14,99,1,241,252,24,248,153,249,135,250,14,0,79,
10,69,21,57,21,223,27,175,26,39,25,86,17,109,18,89,25,232,5,182,9,183,12,52,15,20,16,158,28,3,34,145,28,144,38,43,42,82,42,133,40,164,35,8,30,76,23,238,11,142,
13,19,11,27,20,197,27,160,46,32,58,193,51,96,51,95,56,150,48,46,45,12,32,26,23,177,16,138,16,73,14,69,13,56,8,242,16,50,30,168,30,212,33,75,43,229,30,184,27,5,
26,191,15,159,2,240,1,123,10,41,7,110,248,50,252,219,8,201,25,223,17,105,43,72,55,15,44,97,37,69,24,30,13,106,7,13,2,95,12,62,8,136,4,171,9,225,11,109,5,103,
20,84,26,190,13,116,7,249,9,215,254,136,7,158,0,22,0,199,250,197,252,212,4,109,245,66,242,139,246,4,244,36,255,171,2,129,7,173,11,62,251,234,231,228,236,161,241,26,233,207,
226,24,241,96,251,173,253,119,241,40,240,145,249,24,251,158,255,73,251,89,242,78,238,19,233,40,237,136,236,182,229,68,232,45,240,252,240,68,245,249,244,174,250,207,245,171,245,212,237,90,
233,15,230,160,225,80,231,158,234,195,243,193,237,163,240,121,254,40,246,243,239,221,236,19,240,1,246,101,246,65,253,33,247,45,236,106,239,157,244,123,233,230,231,243,222,69,233,32,240,184,
250,107,247,159,249,210,252,59,247,177,238,191,243,196,240,152,236,170,233,12,234,181,236,109,247,24,251,2,250,111,235,248,232,75,232,102,231,245,230,49,240,207,240,44,232,62,224,31,227,247,
237,56,254,89,4,227,255,238,234,52,246,183,252,195,255,184,6,99,1,57,249,206,242,227,249,112,10,185,4,156,6,14,16,171,13,80,12,74,12,251,0,227,246,48,250,78,253,87,250,10,
242,14,249,227,1,160,245,109,247,170,6,240,5,125,5,197,2,235,254,87,11,163,5,212,2,63,251,140,254,255,252,189,6,121,8,167,4,109,251,116,244,55,249,139,6,228,9,65,2,34,
243,175,249,22,3,225,16,176,26,202,22,105,0,96,252,143,248,80,242,245,239,117,235,254,250,127,9,109,11,211,10,157,9,253,5,238,247,159,249,244,244,234,248,166,251,16,7,111,12,139,
1,125,0,233,255,31,0,120,16,84,17,176,10,24,7,58,18,72,14,3,9,147,13,78,18,186,25,184,15,86,10,199,10,101,7,255,4,90,6,109,7,122,12,82,25,13,17,240,13,169,
18,35,14,200,4,67,8,103,19,106,23,197,20,208,21,190,30,206,25,7,23,204,19,178,4,38,1,198,8,174,8,111,7,87,12,244,6,187,247,75,250,55,0,161,4,16,13,40,7,79,
3,216,9,122,5,137,0,51,252,235,240,23,251,232,251,141,249,77,251,51,254,42,253,133,244,115,243,119,250,242,1,34,255,235,253,31,4,64,8,45,0,37,239,240,232,250,246,89,249,214,
240,119,248,202,7,1,5,22,254,145,245,109,247,95,245,32,249,123,251,157,244,235,247,46,0,82,254,100,250,180,252,18,0,192,253,52,3,96,0,220,0,206,245,241,237,29,245,187,245,212,
243,21,239,38,238,176,234,33,240,59,253,149,254,73,253,69,248,121,245,37,243,186,235,18,233,139,241,64,237,90,241,28,242,164,241,5,246,11,249,188,3,66,16,222,16,0,11,171,6,26,
3,104,252,222,254,72,246,143,253,102,5,201,254,62,242,20,246,123,7,18,11,126,3,196,3,130,5,92,5,82,3,165,253,175,2,43,9,26,253,118,255,13,254,188,4,251,11,152,6,192,
7,197,7,0,15,202,6,135,6,156,12,199,12,29,21,225,19,212,19,46,11,81,6,142,1,87,255,232,5,46,12,153,16,126,23,39,16,103,2,173,1,210,254,24,0,33,5,60,8,55,
7,151,5,84,8,21,14,242,17,112,3,252,254,190,7,144,5,115,254,131,236,112,227,141,233,20,240,18,253,89,245,192,248,10,251,106,252,245,3,148,13,8,11,5,240,50,229,102,220,7,
221,247,227,136,227,167,236,50,246,84,250,32,244,52,237,253,237,207,235,9,228,175,227,214,235,209,239,44,235,222,227,216,215,168,213,26,222,239,234,109,247,61,251,187,237,225,231,61,229,130,
229,4,243,20,239,234,230,233,226,209,231,45,227,67,230,123,242,36,248,23,2,252,8,76,10,31,4,218,2,129,250,64,241,164,244,16,248,63,244,133,241,238,237,138,233,148,242,198,241,199,
244,30,246,132,239,57,236,217,227,220,227,34,228,76,226,1,229,118,230,82,235,181,236,182,229,177,221,102,222,91,228,30,226,221,230,55,228,233,235,29,235,110,230,31,236,108,241,86,250,91,
248,221,250,130,248,125,244,123,248,52,4,199,6,162,253,17,252,192,252,180,249,170,253,93,6,217,11,50,10,244,9,214,9,237,6,78,1,188,0,227,8,168,10,70,4,198,5,129,2,253,
0,97,7,77,9,71,8,78,14,17,20,114,21,107,18,191,17,30,17,154,14,157,14,16,12,50,17,125,20,75,22,192,22,154,23,127,19,98,13,30,18,7,19,55,20,202,27,22,25,128,
18,198,27,194,31,46,25,17,25,160,26,118,18,25,14,185,16,11,20,48,22,78,26,12,29,147,30,81,32,21,34,170,28,58,32,65,34,189,39,225,42,0,33,186,27,198,18,32,24,19,
37,90,27,140,34,248,37,255,33,87,31,199,24,130,20,123,27,1,31,85,27,142,28,100,29,192,20,233,13,200,13,239,3,246,4,86,10,37,20,121,15,136,12,88,9,149,6,6,17,200,
11,120,1,154,6,37,11,111,12,232,6,220,10,122,10,109,3,65,255,216,249,124,1,142,3,8,255,22,2,35,0,245,1,110,254,156,252,134,251,240,252,62,4,173,0,55,0,180,252,206,
249,210,244,224,240,222,242,233,253,148,6,202,17,208,11,98,1,29,252,248,252,100,249,170,243,159,243,94,253,71,9,233,10,131,255,131,248,238,243,157,248,66,241,137,233,24,239,221,238,232,
242,45,247,2,247,159,247,222,242,63,244,120,245,192,239,90,240,205,238,185,244,59,246,249,240,37,241,36,246,101,253,118,246,245,244,17,244,130,240,53,235,181,237,202,237,39,237,74,235,164,
231,190,230,185,246,16,249,85,247,206,241,60,231,66,234,205,238,43,228,1,228,168,236,51,250,185,251,82,252,163,249,204,243,180,248,96,247,160,237,238,233,219,239,15,245,238,246,152,0,190,
251,8,244,17,240,214,236,158,237,219,241,218,248,252,0,21,253,95,246,75,237,87,239,211,238,194,240,93,252,29,255,9,253,114,248,236,247,227,247,167,250,126,253,86,252,87,255,229,6,171,
5,144,252,149,242,212,242,158,246,137,252,9,3,214,248,135,249,183,254,130,3,22,6,17,5,128,7,84,10,183,4,194,252,94,251,115,3,108,5,235,8,128,6,60,255,118,253,24,0,208,
2,205,251,241,250,190,2,159,1,34,5,123,6,115,1,218,251,222,247,12,250,236,252,117,0,90,2,63,1,71,4,65,2,55,9,193,11,242,13,207,14,45,9,45,6,183,3,47,3,23,
255,102,6,90,20,4,16,90,3,96,250,95,254,249,3,96,0,24,3,64,12,219,9,238,5,156,0,19,0,59,3,233,5,206,8,77,4,170,252,232,248,164,251,235,1,78,254,114,0,61,
1,244,0,224,250,237,248,122,251,140,251,18,251,46,246,244,240,135,244,56,241,101,242,70,247,221,254,38,4,218,0,143,250,64,244,111,246,65,246,219,243,95,246,100,249,146,250,151,247,80,
247,18,241,212,246,219,245,172,239,78,238,71,238,157,237,126,241,238,242,64,243,231,241,253,238,202,249,12,3,125,254,12,249,7,251,204,252,70,248,221,243,86,247,24,249,157,248,20,250,225,
0,141,3,197,1,165,253,141,246,51,245,28,244,230,242,173,245,233,246,42,246,108,250,2,251,85,247,114,246,242,253,113,5,199,1,129,250,140,249,226,248,200,248,82,246,237,247,207,251,213,
249,223,251,164,252,214,255,226,251,72,244,199,248,92,254,108,250,131,246,137,248,36,247,0,249,236,246,41,250,188,0,194,253,170,255,124,6,77,9,49,6,189,1,167,4,223,9,248,8,87,
9,17,8,187,6,222,10,118,7,166,10,109,13,155,14,186,13,96,11,183,5,173,255,17,2,12,5,55,6,199,4,240,0,24,0,212,0,5,0,243,251,39,253,207,0,249,5,106,10,196,
11,116,9,55,12,226,13,123,9,3,3,64,2,53,10,196,11,204,11,208,13,65,12,174,9,118,9,57,11,85,13,34,9,231,1,136,2,204,12,203,12,144,13,186,17,173,15,141,6,1,
0,79,253,87,255,146,0,171,7,89,10,25,9,250,1,196,255,176,4,7,7,132,4,106,3,169,4,217,4,50,3,73,4,154,255,106,0,131,251,38,249,98,252,41,1,6,2,54,2,196,
2,152,1,161,251,51,253,42,0,136,254,58,2,246,1,240,255,206,251,238,248,15,248,206,250,214,246,11,244,85,241,223,240,161,245,47,242,5,247,176,251,230,255,30,0,199,254,164,247,20,
248,233,254,84,4,81,7,218,2,67,2,216,4,241,3,217,255,171,251,141,255,112,2,200,6,117,8,15,7,22,3,210,0,62,2,16,7,170,2,201,1,95,3,219,5,119,6,166,11,210,
13,253,13,162,10,226,12,18,19,98,16,208,14,2,16,56,14,43,10,126,7,235,12,251,18,124,20,83,19,105,19,83,15,102,13,222,16,3,21,197,28,60,31,114,27,241,23,243,20,122,
18,54,19,236,28,27,38,111,39,187,34,147,32,78,27,219,22,226,22,141,27,15,26,221,20,61,23,176,29,191,35,44,36,171,32,79,29,134,23,26,20,124,21,9,30,138,29,37,24,205,
25,149,25,169,20,183,17,121,21,69,29,204,30,192,24,150,17,10,17,209,22,238,21,87,24,210,20,247,16,198,11,136,12,184,13,137,16,159,17,67,16,23,13,56,16,95,16,173,19,190,
23,127,20,50,18,135,19,215,16,246,15,22,20,161,20,51,18,152,21,134,25,80,23,127,16,159,12,88,11,70,7,241,7,213,7,174,12,158,10,110,11,236,15,216,21,208,18,188,11,124,
7,101,10,226,8,154,1,190,1,146,8,188,13,210,16,139,18,191,20,9,17,224,13,186,15,42,17,116,16,194,11,92,9,215,11,20,15,243,16,163,22,107,26,181,28,247,23,55,24,87,
26,90,24,2,16,251,11,112,13,232,12,137,11,206,12,137,15,111,14,25,11,214,5,9,6,117,6,198,9,18,14,39,15,238,14,249,17,215,13,83,7,111,5,176,3,250,2,0,4,174,
6,9,6,140,7,150,11,142,14,171,17,92,13,83,7,192,1,86,6,215,8,221,11,103,12,32,5,155,254,65,250,15,251,93,249,78,254,16,4,38,1,219,1,251,252,103,247,94,246,5,
246,88,246,199,248,24,247,8,240,72,235,110,235,19,241,32,245,154,242,183,238,189,237,25,237,138,234,255,234,36,237,227,235,155,227,8,224,106,225,155,224,89,221,191,225,92,233,30,234,190,
236,25,235,205,231,67,229,131,228,130,226,8,234,216,230,196,226,96,223,58,224,182,221,233,224,112,227,205,231,49,233,112,229,175,225,207,225,104,223,58,217,90,216,39,223,151,225,29,221,13,
221,56,217,55,213,117,213,111,216,176,218,201,219,140,219,163,216,255,217,249,216,220,215,139,215,149,213,255,209,109,213,191,214,172,219,163,224,46,227,251,223,50,222,194,220,140,221,172,222,209,
225,25,225,138,221,15,217,128,213,228,215,236,223,101,225,201,225,78,226,111,222,47,222,173,224,57,228,117,230,202,226,202,223,151,219,240,221,44,224,234,226,69,231,131,233,134,230,42,228,49,
225,141,226,220,225,25,224,52,228,124,230,247,230,194,229,42,228,171,228,27,228,160,227,33,229,121,232,130,226,152,224,201,227,199,228,87,230,152,232,18,233,214,229,133,229,219,227,83,231,38,
237,197,235,200,233,177,235,217,237,0,239,126,241,237,240,211,240,147,237,121,230,187,225,204,225,77,229,88,232,83,234,20,239,12,240,26,239,193,239,192,239,95,240,72,242,135,240,243,237,40,
237,161,237,81,242,120,247,111,249,87,249,30,250,56,248,97,249,45,254,249,4,194,5,16,2,157,252,204,245,196,243,2,244,77,248,139,248,102,247,62,248,183,248,23,252,128,5,66,9,142,
11,76,7,115,3,36,252,174,248,177,245,162,243,134,243,77,243,188,243,163,244,216,245,42,245,157,248,213,0,34,11,114,19,74,21,197,24,156,22,123,18,75,13,229,7,142,2,253,250,231,
249,127,254,24,0,241,255,70,254,47,250,66,248,116,243,4,239,141,239,17,243,44,246,67,253,228,1,169,1,210,255,229,249,180,245,65,243,96,244,42,250,128,0,85,252,158,245,95,243,56,
245,21,251,27,254,101,0,225,5,228,8,95,9,145,5,132,4,1,253,44,247,177,242,67,241,70,242,44,245,131,250,208,255,7,254,6,253,78,250,231,248,165,253,17,251,199,249,173,250,191,
249,4,253,253,255,247,254,72,2,246,2,75,3,191,2,80,0,217,252,178,253,246,245,93,241,132,234,188,230,163,228,74,232,221,245,101,253,37,7,31,16,25,13,63,13,82,17,250,21,180,
22,250,16,168,8,194,0,228,250,100,251,68,252,72,255,26,5,41,14,57,17,194,20,128,20,148,14,108,12,233,11,36,11,230,9,240,8,176,12,241,16,157,21,52,25,56,23,185,18,179,
11,90,10,245,10,128,17,57,19,93,14,251,7,59,8,135,4,44,6,147,12,53,20,64,15,218,15,151,21,145,17,5,11,68,14,25,8,22,8,114,15,162,18,130,18,3,15,11,11,78,
12,139,28,196,26,234,31,25,30,98,34,119,35,77,35,19,29,104,26,2,22,147,20,185,16,208,18,48,21,21,21,244,23,166,21,10,17,36,23,242,31,10,40,145,43,200,36,219,22,160,
19,14,15,165,10,163,6,202,14,41,17,169,22,52,28,43,29,174,36,15,28,128,25,217,21,216,12,162,253,210,248,110,249,245,2,39,11,1,12,188,12,143,19,60,22,245,26,94,27,177,
34,52,30,45,20,198,5,29,7,246,4,238,2,108,253,65,253,160,254,112,12,31,16,101,30,150,31,214,25,176,14,143,11,91,2,114,254,226,238,216,230,61,244,212,242,218,236,73,235,116,
240,243,247,236,251,78,253,254,5,38,6,32,254,67,251,45,1,255,4,253,13,32,8,154,11,61,4,244,0,15,251,56,1,80,255,87,2,78,247,121,250,27,254,239,248,99,248,68,249,219,
253,91,253,212,244,17,242,209,240,125,249,94,0,188,12,130,9,164,0,81,243,190,234,240,243,213,249,75,0,202,5,74,10,87,9,79,251,26,251,74,0,199,254,141,254,116,1,76,245,124,
246,177,252,159,249,72,254,252,255,225,253,31,246,12,239,200,235,54,237,66,241,189,0,204,6,244,3,200,249,193,248,94,242,210,248,181,252,191,12,160,6,108,2,235,3,231,1,201,11,81,
18,121,22,132,18,44,15,105,4,221,255,250,8,185,14,71,20,96,29,28,29,219,18,75,8,5,15,151,17,242,22,144,17,76,24,112,24,159,21,144,18,2,24,142,27,120,28,199,18,146,
9,64,20,2,28,173,26,140,31,233,37,98,36,188,36,113,28,173,26,56,23,9,20,170,24,194,29,107,25,68,29,65,23,50,20,92,23,166,25,23,28,228,30,57,32,151,33,126,27,240,
26,54,26,162,20,218,8,44,0,95,5,46,20,183,32,10,37,80,30,231,20,153,26,133,29,3,32,161,17,162,17,78,19,144,20,210,15,211,14,207,10,104,13,101,20,134,25,234,25,25,
21,217,9,170,11,36,19,204,32,203,28,2,17,192,1,238,0,192,6,97,16,87,32,99,37,57,32,3,19,7,255,210,250,168,245,179,246,227,1,227,4,8,254,140,251,162,241,213,250,85,
9,160,19,19,22,65,20,75,13,9,2,249,1,137,8,241,14,226,14,46,13,218,252,231,245,218,247,147,251,26,6,53,10,194,255,69,249,147,251,161,2,87,6,93,10,24,14,43,18,38,
16,8,16,44,11,203,6,57,2,187,2,50,1,116,254,234,250,26,246,65,244,51,248,124,253,55,254,198,245,3,249,75,248,156,250,237,242,187,244,141,244,248,242,236,246,3,244,241,249,140,
252,230,247,195,233,217,227,63,225,39,229,148,245,62,2,5,0,80,249,151,240,74,240,43,238,132,236,215,228,160,231,136,237,63,250,8,252,244,250,11,248,63,243,215,240,147,240,87,237,117,
232,90,232,148,236,252,242,158,244,193,245,113,255,54,250,157,250,222,252,93,251,4,0,45,4,225,4,199,252,245,234,37,218,201,222,242,237,235,2,235,10,2,8,217,255,39,245,158,239,132,
241,150,240,224,237,26,238,207,250,181,4,241,3,15,247,55,248,229,251,132,3,15,6,133,2,175,0,232,252,201,251,161,3,111,8,37,4,62,0,211,248,128,243,80,248,148,245,220,254,189,
14,110,24,199,17,231,252,96,239,84,237,9,240,157,249,116,7,8,19,27,19,224,10,46,11,6,9,116,255,222,251,175,4,210,11,204,10,255,5,98,2,23,253,36,248,164,249,206,253,71,
5,13,8,202,254,83,251,212,247,151,251,234,252,115,244,93,236,129,232,50,232,237,230,174,240,164,241,62,244,87,242,236,245,128,242,60,239,213,232,232,235,17,242,45,250,126,8,226,14,182,
254,62,235,173,226,38,229,89,243,121,4,196,15,6,14,125,253,245,245,114,240,236,247,32,254,22,2,67,255,93,253,90,248,57,249,238,247,18,247,219,243,140,239,199,246,158,247,133,238,166,
242,224,244,161,249,76,252,11,247,254,241,113,239,242,237,134,240,164,245,20,253,141,252,32,247,175,246,95,240,237,232,93,233,212,238,30,248,208,248,239,241,135,232,218,226,41,219,110,213,215,
214,93,224,31,231,113,236,247,228,0,222,187,220,38,230,178,240,222,250,9,246,249,232,7,223,2,223,90,227,246,235,210,243,145,245,112,252,83,251,219,243,52,230,19,225,9,225,193,228,118,
237,138,233,41,225,151,222,169,225,117,222,188,217,246,213,204,215,215,226,145,235,254,238,57,236,6,225,199,223,76,227,252,236,75,235,69,228,71,219,20,222,93,236,150,250,167,255,14,246,158,
238,214,233,213,232,121,246,216,249,89,246,67,247,121,1,2,6,5,3,198,239,124,229,146,231,179,243,112,255,249,6,193,254,138,243,31,232,150,241,188,253,92,2,194,5,173,5,238,4,96,
8,169,0,58,246,53,249,213,1,157,12,199,13,198,8,212,3,241,1,146,254,2,6,80,15,109,24,253,26,37,29,151,31,226,30,142,21,76,11,230,6,104,2,51,1,27,255,37,1,17,
7,146,7,81,16,247,21,92,19,37,5,117,248,153,252,241,9,226,15,100,15,172,12,197,10,152,10,151,14,246,12,111,9,75,3,55,12,245,18,48,19,186,10,21,254,133,252,136,12,178,
26,174,28,32,24,110,20,124,11,214,0,193,5,245,13,192,17,82,12,30,10,27,10,108,2,107,251,58,253,106,254,190,251,179,249,43,250,239,250,39,251,68,253,14,252,159,255,131,11,136,
19,60,8,208,247,185,237,244,233,144,237,20,246,55,1,191,2,33,253,60,241,100,238,188,242,165,251,89,1,167,3,20,248,129,232,120,224,13,223,233,234,70,241,249,244,55,251,132,254,55,
0,170,246,30,241,108,240,185,242,154,248,251,243,130,242,69,244,117,241,156,240,238,241,24,239,198,237,253,241,41,241,145,246,124,244,107,242,97,245,107,248,66,243,125,239,35,237,84,236,76,
240,99,2,203,12,209,15,95,14,63,10,63,255,76,254,117,251,155,253,123,6,233,11,145,8,241,2,195,251,43,250,116,248,96,250,49,249,18,1,180,6,78,9,145,6,0,4,80,3,218,
0,16,1,98,2,144,5,163,7,101,7,242,16,52,23,94,21,133,11,49,2,35,255,108,3,145,10,181,14,1,17,42,22,84,18,36,13,79,9,11,6,26,6,79,9,231,16,61,27,70,
21,228,8,156,1,107,8,172,15,244,21,23,28,51,35,208,30,126,28,169,25,77,20,61,18,77,22,171,26,80,32,33,37,189,27,241,21,158,17,6,18,66,19,122,28,213,31,3,37,88,
37,214,28,18,23,51,19,23,16,253,9,163,13,236,11,214,8,10,3,221,11,184,18,227,17,225,19,232,13,6,15,182,9,203,10,157,13,41,17,149,17,254,17,223,15,117,3,216,3,186,
2,220,10,152,18,225,21,102,14,174,8,132,8,94,3,245,251,51,251,109,2,250,5,254,4,236,3,23,255,38,2,184,4,26,16,198,19,79,17,4,9,226,3,136,254,161,0,217,1,217,
250,207,244,197,242,133,246,126,249,49,3,247,8,4,15,183,14,21,8,176,250,59,241,30,240,34,242,151,248,180,250,178,251,149,250,73,249,107,249,187,247,198,252,184,251,9,0,15,1,249,
1,207,252,226,246,232,238,251,235,66,237,14,250,117,6,249,11,204,5,149,2,217,251,127,253,255,255,71,252,20,249,217,248,173,248,6,1,85,10,15,13,203,15,84,18,233,14,240,10,88,
3,216,254,176,5,74,16,206,13,128,10,46,7,159,254,129,246,209,250,145,3,157,8,76,12,33,11,201,9,61,9,49,4,238,252,46,245,163,245,68,252,50,8,53,14,106,20,132,9,16,
251,130,244,195,1,113,12,151,19,2,23,104,17,133,11,185,1,155,253,240,255,159,3,105,2,18,253,128,0,187,1,10,5,232,5,40,8,32,9,181,9,69,2,92,251,23,249,176,252,112,
253,197,253,28,247,179,245,231,246,7,248,46,252,42,252,197,251,92,255,161,3,162,4,127,253,105,249,121,241,219,233,16,231,83,238,91,245,59,253,44,3,112,0,149,255,120,255,232,254,170,
2,94,5,14,254,226,246,220,239,215,240,71,250,193,248,179,245,107,245,184,248,144,248,226,250,41,248,193,245,150,237,214,228,189,220,195,221,9,225,48,228,91,232,228,240,37,245,104,239,252,
231,21,236,39,241,158,248,7,247,154,244,81,235,181,234,40,233,123,233,18,237,17,243,51,248,215,255,98,3,88,3,233,253,114,252,4,249,95,250,108,245,167,243,130,247,94,241,128,235,212,
236,187,241,57,249,245,0,63,3,86,254,62,246,72,245,32,250,18,251,197,246,243,238,55,234,85,234,10,239,25,247,89,251,37,0,169,7,150,7,166,255,117,245,213,239,200,238,237,243,103,
253,43,1,255,252,158,247,187,245,102,246,69,252,14,0,123,5,252,12,101,19,115,18,113,5,245,244,253,236,49,235,255,239,35,249,131,3,154,10,247,17,85,19,55,18,136,13,125,8,248,
9,84,13,243,10,185,9,12,4,230,2,184,1,72,0,198,255,142,255,182,4,43,19,194,25,8,28,189,18,113,11,77,4,107,5,99,3,191,10,140,9,240,12,46,20,99,23,34,19,184,
15,171,9,253,10,41,14,100,10,69,6,103,11,74,20,106,20,34,11,199,253,217,242,30,246,122,5,130,18,38,19,168,17,18,12,54,14,142,18,252,9,172,255,100,250,154,247,111,254,108,
4,210,4,28,8,180,12,79,17,218,21,250,15,26,10,108,13,39,23,26,29,124,18,99,0,67,246,101,246,216,0,82,13,164,16,3,22,254,26,27,28,121,25,17,15,189,1,233,255,113,
0,39,2,181,1,223,255,168,252,245,253,222,0,130,1,6,4,191,8,247,11,9,14,123,9,221,2,225,252,142,251,6,246,225,243,54,240,122,240,38,242,141,246,172,250,217,255,128,251,255,
246,203,242,167,243,172,246,233,244,200,242,36,242,179,240,225,239,149,239,99,239,51,243,186,250,255,255,33,4,97,5,128,6,228,4,255,3,226,0,49,252,103,250,62,253,35,4,131,9,178,
8,225,255,229,254,130,4,235,2,65,3,234,3,89,3,154,4,202,255,248,251,211,245,32,246,217,253,3,6,134,10,200,12,193,14,180,19,71,19,177,13,105,3,211,249,48,247,67,2,16,
9,206,9,13,12,27,13,171,14,47,19,229,20,243,24,156,25,42,23,81,19,141,10,207,2,118,250,178,247,83,250,42,0,5,9,228,18,45,29,52,35,142,33,216,22,53,15,52,11,105,
8,186,8,137,11,89,12,131,14,126,15,170,16,29,17,168,13,38,15,87,17,216,17,186,14,94,6,255,255,134,252,31,254,32,254,79,248,250,246,171,254,151,10,226,20,152,21,41,15,200,
6,130,2,57,5,156,12,70,12,164,8,166,8,249,8,243,3,76,250,14,242,140,245,133,6,185,26,164,37,117,38,48,30,87,21,124,12,224,0,187,246,200,237,16,242,58,0,239,14,190,
24,239,24,10,24,190,18,130,12,11,11,17,12,221,14,183,21,200,23,67,22,154,13,228,0,151,254,185,255,45,6,78,15,83,21,71,27,32,26,38,21,243,11,110,3,253,255,114,5,125,
8,134,7,24,5,206,252,181,0,179,253,49,251,166,244,97,243,96,253,214,8,176,12,161,2,158,248,81,232,85,226,16,230,113,238,115,246,171,1,148,11,74,14,254,9,219,1,4,247,135,
235,216,239,99,246,242,249,99,245,112,241,62,246,130,252,40,253,79,255,236,253,3,251,226,246,55,245,206,236,11,232,245,234,233,234,152,237,94,238,149,239,45,242,48,247,78,255,68,254,41,
253,129,251,188,252,25,252,49,251,134,246,119,249,30,247,237,244,252,242,37,238,69,234,108,241,45,1,86,8,203,9,62,6,19,255,47,245,201,239,180,231,19,227,53,238,13,248,96,254,215,
253,235,245,73,239,231,242,88,249,90,2,71,8,94,7,30,3,246,1,193,252,231,239,141,234,42,234,28,239,183,249,149,1,255,4,163,8,49,13,49,11,193,7,74,1,29,250,10,244,183,
247,143,249,142,252,71,254,138,247,26,248,161,244,110,244,63,249,0,1,46,3,194,2,176,255,111,244,187,232,240,226,68,227,213,227,18,234,173,238,29,246,48,253,201,252,253,245,42,232,179,
221,206,219,250,223,9,226,94,230,177,231,249,231,128,231,253,228,7,223,166,221,106,230,204,242,183,245,193,244,115,238,249,233,41,226,64,220,250,213,212,213,84,215,122,223,218,227,254,226,97,
225,216,229,23,233,226,234,227,236,207,232,90,228,25,229,50,231,92,229,5,219,44,216,251,221,99,230,199,238,145,243,185,246,226,251,137,252,10,248,244,234,210,225,9,227,162,230,83,232,195,
237,47,238,20,240,137,243,22,245,248,245,227,246,168,248,19,253,132,1,228,253,215,249,115,241,141,236,74,232,154,234,168,236,165,241,33,251,234,252,173,255,173,252,199,247,140,239,59,238,194,
241,140,241,190,244,111,247,188,252,69,255,140,255,127,252,156,245,156,243,81,251,91,5,195,5,234,255,86,244,64,243,196,244,93,248,190,254,26,2,1,9,242,10,146,11,252,7,110,2,35,
253,140,250,10,253,249,253,102,0,25,248,155,245,24,244,75,244,207,242,115,245,152,249,107,255,255,5,56,6,13,7,81,9,228,5,58,250,237,237,112,236,145,240,131,253,146,6,58,12,226,
7,199,4,252,255,106,2,134,1,119,252,145,250,93,247,0,252,154,253,97,246,33,245,246,243,212,252,118,4,202,8,12,11,170,13,19,9,164,9,174,7,139,0,71,249,104,250,210,3,52,
10,150,6,241,253,84,251,203,2,157,10,162,12,215,6,123,9,203,11,130,12,202,2,15,250,52,252,213,255,180,251,70,247,229,248,197,252,108,9,252,24,98,28,144,13,203,246,201,233,161,
235,10,255,100,15,125,6,227,242,60,231,233,240,113,7,79,16,48,9,231,252,96,241,165,242,71,253,175,5,75,5,143,255,59,251,249,250,112,0,171,5,72,1,96,1,115,4,230,11,26,
15,66,4,203,247,25,241,55,249,58,6,200,19,203,12,68,254,72,250,210,10,251,20,252,20,149,6,196,243,204,248,214,14,167,36,145,28,210,10,47,248,186,255,226,17,35,28,128,26,169,
10,21,4,110,10,190,34,43,27,146,12,111,245,84,252,158,19,108,51,231,56,201,31,37,254,206,250,161,14,148,30,197,32,30,15,66,11,113,10,141,34,165,34,188,32,221,4,94,2,193,
5,157,27,72,29,178,16,152,253,250,250,186,14,50,16,231,23,16,7,3,13,0,16,247,46,196,48,70,35,222,2,134,243,32,7,179,24,17,45,253,31,188,21,6,253,7,12,28,21,32,
30,49,26,0,15,31,8,152,19,37,39,138,37,242,20,72,253,103,240,159,1,6,26,117,26,187,254,178,246,186,248,35,21,237,27,63,5,170,231,180,217,173,231,217,7,135,35,72,17,56,
242,181,225,151,227,90,246,206,254,194,250,2,228,142,229,65,230,35,251,170,244,254,228,47,223,63,239,84,6,48,17,250,7,157,234,142,214,164,228,175,243,226,254,157,249,158,236,173,227,53,
248,5,10,233,22,156,10,9,248,92,243,88,252,49,12,182,23,100,16,62,247,59,236,172,255,173,11,68,10,167,250,142,239,146,238,94,253,233,6,242,2,216,240,18,229,153,234,168,245,164,
242,116,222,225,204,224,195,68,221,170,7,172,12,63,249,133,215,171,212,21,247,217,25,179,34,19,23,161,8,134,10,252,29,9,30,94,33,158,31,98,17,23,10,185,12,159,8,6,2,246,
251,80,3,20,21,49,36,218,32,213,16,154,251,183,236,168,0,157,15,189,241,232,215,232,232,236,7,242,23,58,10,125,23,183,25,89,31,201,10,190,25,57,52,170,45,96,20,236,250,16,
249,42,12,170,40,174,37,23,29,11,9,239,248,205,254,56,6,18,6,127,250,31,240,207,249,159,8,147,35,203,47,139,46,135,17,75,26,19,25,116,16,57,246,137,239,253,231,44,226,33,
229,48,3,186,50,192,57,127,37,24,27,37,34,153,6,226,231,119,235,124,245,209,232,195,207,197,226,110,18,119,31,111,5,1,30,231,27,46,9,142,0,107,247,9,1,60,8,54,13,36,
2,182,2,230,250,131,248,91,254,80,3,137,25,90,50,217,29,157,247,130,223,180,213,159,249,87,5,95,3,47,249,170,245,40,239,145,1,20,3,91,223,255,199,1,208,54,229,150,10,252,
33,212,35,220,28,25,4,63,240,184,249,253,245,224,16,126,25,63,21,0,34,132,254,29,255,213,251,28,49,99,38,53,30,120,28,2,49,207,26,131,10,178,34,70,37,231,27,203,34,226,
44,106,12,9,6,232,17,107,5,11,2,195,6,221,27,87,15,172,2,91,0,124,21,71,25,68,255,45,3,173,3,171,250,130,226,219,239,197,10,137,13,28,246,96,241,224,240,67,233,69,
238,106,237,18,233,31,241,254,226,67,237,113,11,168,15,107,5,138,12,253,10,30,13,93,251,72,254,122,1,71,17,105,10,159,8,159,16,40,39,92,51,94,13,74,3,236,243,141,6,167,
17,172,238,108,248,120,16,249,18,210,250,125,16,2,28,8,4,192,242,234,244,64,0,22,12,232,242,64,212,143,227,159,239,130,237,179,222,49,244,211,0,242,234,249,222,127,229,21,229,173,
212,30,204,106,230,128,243,13,13,51,8,235,230,63,248,176,2,1,252,241,250,226,248,248,15,96,37,173,46,52,32,209,34,132,5,196,252,80,5,8,25,79,41,172,13,210,216,214,213,247,
241,118,0,74,251,234,252,127,248,31,243,203,250,24,4,102,43,5,18,57,239,238,218,156,240,239,243,59,20,43,15,11,23,14,239,56,211,250,237,174,5,254,5,231,249,141,218,225,198,237,
220,141,224,240,230,199,237,175,238,183,4,210,16,196,16,57,20,195,1,145,4,245,7,7,2,4,239,242,252,191,252,7,244,97,253,44,17,64,12,48,1,174,9,243,20,156,15,205,253,234,
234,90,241,90,230,242,240,182,6,59,20,226,7,1,250,53,234,46,251,249,244,135,236,97,253,241,252,8,210,24,194,233,220,69,242,3,232,204,241,202,240,134,255,134,17,44,4,28,3,108,
13,245,228,227,205,247,211,249,232,46,242,144,224,95,208,38,222,21,226,18,230,142,208,20,233,175,245,172,233,89,225,56,0,91,19,35,27,15,31,176,22,212,18,169,249,90,5,21,10,214,
6,74,251,217,242,198,228,50,227,185,8,224,255,69,236,105,242,36,237,186,7,48,14,199,7,71,249,21,244,5,247,215,21,200,13,99,240,171,254,166,242,226,220,178,246,177,3,151,9,136,
234,78,253,160,254,171,0,175,3,59,4,13,22,202,15,177,248,127,255,152,251,176,239,222,238,118,224,35,233,39,230,66,230,124,251,255,247,57,245,156,216,152,198,42,225,122,245,156,232,86,
217,90,250,199,14,167,38,157,12,236,3,106,252,24,240,205,234,39,14,244,20,159,244,75,233,78,223,65,238,234,233,4,226,165,240,254,244,166,253,30,252,179,11,182,245,211,245,155,251,102,
7,64,8,246,251,127,0,154,239,149,3,31,244,179,252,232,231,213,219,94,211,69,243,161,5,109,246,36,249,91,240,122,5,68,250,69,236,158,227,18,217,229,216,10,211,144,237,176,238,156,
234,58,240,95,9,88,25,18,15,125,243,232,214,42,235,16,243,241,0,117,253,57,22,54,16,34,10,130,1,130,9,96,253,44,234,181,220,107,251,181,10,6,247,253,234,156,243,190,240,98,
250,24,230,81,228,210,244,39,250,249,234,148,232,160,238,135,248,133,2,23,0,127,15,252,13,42,15,241,16,38,41,160,44,75,36,29,248,217,242,237,251,20,251,11,248,221,1,74,239,234,
223,177,248,218,249,16,8,150,253,174,250,107,1,180,19,150,10,193,13,52,24,41,11,116,30,190,36,83,4,208,250,36,250,208,0,6,0,83,11,12,17,213,7,66,13,82,12,7,26,160,
23,234,44,99,26,89,31,119,7,90,42,41,30,116,12,44,30,73,42,239,28,75,16,67,29,107,31,14,5,183,251,107,9,146,27,106,8,238,6,225,245,20,250,255,1,112,13,240,21,126,
20,21,7,130,0,32,12,179,31,16,41,173,30,219,4,237,9,105,23,114,16,230,253,182,18,83,21,225,19,231,255,204,15,119,31,73,6,191,254,1,254,218,246,94,232,60,232,11,13,18,
8,32,255,198,246,213,11,156,19,42,27,253,41,133,45,207,53,157,49,145,44,205,27,246,11,81,5,165,5,39,16,151,4,228,14,108,245,69,241,127,4,43,253,212,224,155,203,206,215,50,
214,21,227,196,238,3,242,196,224,114,247,202,21,194,25,66,15,83,11,180,30,145,48,190,23,124,15,0,1,166,246,149,228,171,254,174,248,201,226,86,199,13,218,135,244,32,252,204,245,46,
223,129,2,216,22,73,22,62,25,22,13,255,13,246,10,54,0,61,4,93,10,244,255,169,225,22,10,100,28,102,10,102,12,118,30,60,33,119,17,116,254,0,1,60,252,72,234,106,229,67,
230,215,229,144,231,243,234,187,229,223,225,250,223,90,229,29,255,156,17,155,7,57,240,88,228,172,228,146,228,243,240,97,230,31,242,250,9,56,8,24,14,142,29,237,23,44,22,71,1,26,
10,77,14,113,238,219,238,48,25,248,250,167,1,255,251,233,22,171,12,145,16,194,25,23,18,196,0,31,19,196,11,39,253,143,35,241,14,212,15,149,252,126,235,107,247,116,5,192,11,148,
2,198,6,138,33,143,30,184,8,154,250,37,2,129,20,186,41,252,14,25,23,21,29,47,22,14,5,229,6,245,38,51,20,62,249,176,249,203,20,102,10,215,244,250,239,90,248,242,231,37,
225,60,240,186,2,118,31,228,249,117,1,42,12,194,32,149,33,15,50,191,56,108,36,18,30,72,9,149,13,23,9,212,8,22,26,145,37,179,35,162,15,223,9,96,18,218,32,230,16,154,
1,168,11,29,1,166,241,239,206,160,232,140,229,183,234,108,240,155,11,94,249,228,221,6,252,14,23,195,34,9,9,131,13,101,251,150,230,188,231,185,253,112,3,21,254,91,10,7,16,132,
21,9,22,16,26,232,12,169,6,37,246,60,233,174,249,155,251,77,0,30,248,78,254,185,252,160,13,61,253,198,243,211,6,135,33,56,14,45,18,208,25,71,26,97,0,208,13,157,56,237,
44,17,18,25,5,91,12,86,253,163,247,226,243,209,254,179,7,160,9,192,0,156,8,49,255,12,0,204,255,61,0,85,239,211,249,98,245,130,250,12,15,11,19,42,248,235,242,241,3,53,
254,81,238,237,233,90,255,117,3,139,242,110,0,199,7,115,255,156,9,26,14,153,16,33,235,108,224,241,225,212,235,26,231,18,2,76,6,176,250,16,248,223,254,179,10,114,252,174,5,101,
16,64,5,170,251,199,249,113,1,5,4,22,27,173,7,102,248,58,249,8,0,202,245,255,5,83,7,242,0,10,251,29,240,74,251,174,3,106,225,174,200,235,222,66,245,95,221,118,208,70,
228,2,247,125,255,148,14,78,24,127,30,183,253,212,247,186,0,215,247,127,233,68,239,190,229,101,239,175,231,52,240,81,238,141,244,11,246,248,237,195,232,105,247,204,253,179,5,58,14,85,
16,46,17,54,3,81,233,176,250,208,247,60,251,219,19,227,38,234,4,82,245,134,255,6,252,210,241,196,251,12,9,192,13,44,252,66,3,88,9,101,7,134,2,104,8,6,3,146,247,46,
253,240,242,158,218,56,211,100,214,0,221,67,230,107,245,33,6,191,10,72,5,203,18,221,23,134,250,95,1,37,2,165,247,87,215,192,210,68,226,170,233,61,235,167,237,137,243,229,244,160,
238,166,4,205,11,39,242,25,223,47,237,123,244,83,237,96,215,23,216,10,219,229,225,125,233,147,234,123,237,188,9,49,3,13,12,91,12,195,252,168,240,185,241,95,2,238,14,38,246,213,
245,163,15,117,46,149,41,5,39,85,44,73,30,178,17,187,4,1,1,206,14,137,253,107,3,195,4,8,240,104,243,241,2,188,5,56,1,114,251,205,237,30,235,216,218,187,234,207,255,151,
0,123,12,58,13,34,13,247,16,203,29,235,25,132,16,71,12,230,10,71,240,211,249,126,1,20,1,234,253,46,240,240,225,193,230,32,215,20,219,170,223,109,243,252,234,214,247,167,13,174,
12,102,247,3,243,193,0,110,241,242,243,218,5,7,8,41,15,169,10,135,9,192,31,224,31,243,30,47,13,135,9,27,247,54,244,166,233,16,246,191,248,223,255,52,239,36,245,2,247,250,
249,4,253,217,19,46,32,20,22,65,251,222,253,157,11,161,3,160,247,87,12,7,12,11,4,232,5,87,26,185,37,153,24,101,24,24,18,155,21,29,10,30,11,83,25,172,255,82,244,246,
228,172,229,132,245,186,16,209,34,153,34,55,28,18,16,105,3,161,254,175,254,33,13,192,7,145,0,83,2,76,10,190,250,220,19,150,30,224,25,113,24,182,34,191,18,170,10,107,6,233,
4,112,5,155,255,31,7,44,19,151,23,44,6,75,7,137,8,113,3,95,4,90,21,68,18,48,12,148,14,40,2,197,255,111,12,182,9,198,250,194,5,139,13,56,29,41,29,163,19,172,
22,201,39,152,32,120,34,136,46,28,36,78,9,240,246,246,253,206,242,90,250,114,12,145,28,22,38,239,20,166,16,66,30,99,14,156,253,50,11,10,23,146,10,76,16,225,246,220,255,160,
15,71,25,201,18,131,20,101,22,59,11,61,250,39,11,49,25,60,29,92,11,135,8,63,7,126,253,173,235,172,255,82,4,161,247,254,237,111,1,238,3,100,247,137,249,232,250,254,231,167,
223,179,238,169,246,101,242,151,233,131,248,58,254,84,0,108,2,164,10,124,16,108,22,169,3,151,253,141,234,177,235,227,230,163,240,86,231,154,243,73,239,45,243,151,238,217,248,106,238,193,
234,186,247,61,2,131,246,91,239,135,238,60,238,240,224,157,231,78,252,6,1,18,247,156,247,127,246,28,2,238,5,248,7,134,9,136,246,74,237,25,232,94,234,189,241,202,231,124,235,82,
243,109,2,142,255,213,252,190,235,132,246,103,248,44,230,238,218,72,227,29,245,84,236,125,245,70,242,219,214,39,205,96,213,67,236,146,243,130,245,162,241,20,252,13,223,226,226,179,231,117,
246,232,246,72,235,254,238,245,241,70,235,251,242,7,249,67,0,198,244,51,246,19,244,64,242,8,242,185,241,65,241,2,250,212,249,208,249,236,6,103,15,31,22,96,11,55,13,58,14,23,
9,198,249,6,6,141,6,124,4,198,7,60,18,227,33,15,27,174,13,139,17,124,25,34,14,239,6,192,5,102,6,247,248,75,244,239,243,249,7,252,5,140,16,188,22,138,16,4,3,25,
3,203,1,54,13,247,24,240,27,100,24,52,11,120,252,89,250,170,255,207,249,204,245,215,235,226,234,9,1,33,22,82,14,202,23,83,23,131,10,225,243,60,253,122,5,109,248,128,247,187,
239,58,248,16,252,216,253,137,8,118,11,181,8,231,249,60,253,10,253,148,1,33,4,50,3,63,3,128,249,143,7,103,7,73,19,17,28,177,23,67,20,66,1,226,249,19,246,188,251,149,
250,226,3,86,254,148,5,197,9,123,14,59,240,33,239,198,253,156,243,16,238,198,250,26,251,126,244,139,220,131,223,101,227,7,237,215,221,223,215,60,230,72,215,209,217,43,219,32,234,224,
232,109,238,138,228,62,230,208,247,34,244,35,236,128,236,27,237,172,232,27,233,180,239,215,233,106,246,193,241,208,245,152,232,208,216,33,201,63,233,75,236,88,218,100,215,76,217,128,219,106,
212,241,232,91,236,207,220,43,221,46,233,20,243,113,237,127,242,139,239,136,234,160,241,12,227,109,224,124,228,14,250,124,1,230,6,95,5,204,3,40,248,62,238,36,246,152,248,124,238,227,
223,241,236,91,238,1,243,42,234,0,234,164,233,185,237,140,247,53,255,199,3,211,249,42,243,36,244,84,237,235,236,56,236,31,247,47,240,67,0,80,3,143,2,122,0,147,247,16,237,128,
254,235,7,84,246,115,240,67,246,236,243,2,240,14,237,18,248,222,252,82,244,77,233,68,249,33,12,52,254,137,237,240,231,107,241,146,243,113,242,223,246,175,0,217,5,55,6,230,18,119,
22,142,252,131,225,233,231,103,246,132,2,235,255,158,243,153,243,82,1,137,16,182,27,184,27,255,11,222,11,44,21,149,24,60,15,240,16,190,6,242,8,235,7,196,2,75,5,166,12,4,
18,178,28,20,38,186,34,188,31,24,23,253,28,0,42,199,34,14,18,51,18,184,37,147,28,128,13,78,23,164,24,94,18,186,14,25,23,62,32,17,27,90,21,210,19,78,13,249,18,22,
25,64,28,48,17,168,6,151,6,142,2,223,7,188,16,71,17,33,15,208,17,158,16,213,4,27,8,26,15,56,11,2,5,165,7,163,15,37,17,60,2,216,5,199,4,38,249,159,237,196,
247,33,247,185,248,0,250,132,247,62,254,120,239,66,239,134,255,5,17,91,21,176,14,227,247,80,1,91,21,128,18,57,10,224,14,9,17,185,7,235,5,136,10,218,16,194,10,166,4,128,
7,150,9,92,2,138,248,22,0,108,254,100,245,134,243,235,241,151,239,248,246,124,254,43,6,118,254,181,244,248,250,64,3,69,16,187,15,22,5,148,11,160,255,121,5,112,10,5,14,141,
6,116,249,167,1,14,18,7,26,141,7,27,17,152,30,231,32,94,29,187,27,156,34,124,20,134,16,221,12,90,30,73,33,201,44,201,46,225,38,12,34,35,24,249,17,176,19,183,21,60,
18,103,17,253,20,182,21,122,13,179,0,48,17,228,31,70,45,135,44,99,31,12,25,196,12,230,25,169,35,156,28,220,23,192,22,28,21,80,26,80,37,86,37,55,27,158,30,227,34,220,
38,212,41,118,39,28,22,159,21,153,20,42,15,157,11,60,6,79,13,0,30,117,23,79,9,188,28,70,29,74,19,217,24,117,32,76,21,92,2,132,4,14,5,33,10,202,6,70,6,60,
7,96,0,142,9,197,7,249,2,221,243,3,241,235,244,213,245,58,1,92,1,37,254,85,250,184,4,172,1,181,254,67,1,252,13,32,2,131,237,135,245,145,250,31,252,66,255,14,17,77,
16,207,0,119,252,176,254,244,254,142,240,38,242,128,249,193,251,53,2,179,248,110,248,128,252,193,3,134,248,20,226,155,227,250,238,0,249,26,243,0,3,231,254,76,251,8,11,207,38,151,
30,238,11,194,249,55,11,49,5,16,253,201,252,198,0,30,0,25,9,56,8,249,5,15,249,249,246,90,250,164,246,88,238,153,240,103,247,78,242,42,253,176,254,213,254,150,1,107,0,128,
0,118,251,136,254,14,247,69,234,185,244,230,249,11,1,113,0,199,253,183,241,139,245,28,238,151,251,61,12,103,2,22,254,165,250,149,2,17,254,182,251,78,1,102,255,123,249,166,249,176,
243,217,252,253,252,162,234,231,233,79,247,185,247,96,0,59,245,161,0,66,251,229,238,23,243,233,252,240,251,144,244,104,241,49,246,51,244,183,248,131,255,228,7,247,6,63,12,79,7,96,
11,16,8,149,7,24,7,129,8,125,7,94,1,18,244,163,0,14,18,127,251,85,239,197,253,185,252,196,241,137,254,38,0,134,252,143,239,121,241,179,241,212,234,197,241,144,245,118,243,24,
248,111,244,220,242,49,250,239,1,86,253,124,247,160,242,232,245,63,250,118,247,30,253,20,14,167,5,47,249,42,246,66,2,207,245,225,242,180,234,223,241,184,241,172,247,207,254,92,250,46,
238,183,245,30,251,57,0,131,1,188,4,178,252,177,2,243,232,75,232,142,240,247,242,216,242,145,243,253,232,43,239,140,243,226,229,92,225,91,226,248,218,54,227,92,225,8,232,186,217,223,
223,183,232,167,240,17,239,146,233,135,230,110,248,44,0,210,240,172,245,124,243,252,230,77,240,186,250,116,243,136,250,117,250,215,244,143,242,115,247,128,247,114,250,127,2,213,0,158,6,162,
9,212,253,205,239,197,238,137,239,163,246,52,255,1,248,151,245,144,5,111,1,192,246,178,251,12,255,245,253,190,244,180,2,178,244,200,242,31,238,221,235,185,245,219,10,63,251,177,242,148,
4,34,3,143,1,214,7,157,5,72,241,215,252,129,8,240,3,50,255,172,253,26,246,2,251,209,12,181,1,183,3,71,15,151,3,163,251,247,255,152,253,6,248,194,252,80,2,106,7,60,
13,11,2,157,245,191,2,42,6,80,242,163,7,57,27,238,9,97,6,16,9,68,1,148,14,88,17,36,8,230,11,180,25,175,11,214,9,21,255,136,250,134,249,133,17,31,16,127,12,40,
12,181,4,41,253,147,14,118,16,140,16,50,10,236,20,49,14,224,15,33,20,156,14,105,15,238,17,236,17,239,9,109,8,154,255,180,3,16,11,241,3,227,9,3,27,178,9,84,3,226,
4,238,6,202,254,76,254,64,245,114,2,175,10,224,4,66,251,236,0,4,4,68,10,231,255,35,8,28,6,144,251,222,8,71,18,233,18,200,30,162,19,11,14,115,26,232,16,233,1,188,
250,42,240,207,228,224,248,86,246,112,243,172,255,108,248,133,230,134,244,33,250,210,237,198,236,5,240,70,233,145,235,99,250,25,241,121,240,59,237,153,245,186,234,94,236,48,234,58,229,202,
222,58,220,232,235,17,231,73,226,252,241,46,233,58,238,89,248,173,232,240,227,184,237,51,240,185,230,222,235,107,226,116,225,239,234,254,236,247,253,50,15,178,6,84,0,75,21,61,6,188,
235,144,237,31,242,173,240,150,232,54,226,82,229,2,225,86,226,198,227,106,239,121,248,128,245,104,248,36,8,123,250,10,249,64,4,206,239,103,233,212,241,241,246,178,236,35,246,17,240,98,
221,138,231,237,233,11,227,86,228,60,226,236,226,127,245,162,234,135,231,159,247,5,230,229,213,121,225,206,231,84,222,101,228,165,233,153,244,251,242,98,245,26,248,48,242,215,243,98,253,36,
251,97,1,27,14,8,2,122,248,50,5,252,246,8,237,92,243,91,235,254,230,167,237,99,246,244,253,168,2,136,253,51,2,227,17,200,29,39,21,29,22,145,10,159,2,79,2,136,4,156,
252,108,243,146,237,168,231,250,248,124,247,48,239,216,244,190,1,191,249,61,253,246,10,134,5,68,16,142,18,247,10,113,6,39,21,14,8,99,252,211,4,149,10,235,251,201,6,254,1,185,
5,93,16,254,27,173,22,156,18,133,3,146,3,48,18,225,9,75,11,78,255,142,248,192,234,144,229,79,227,19,236,177,226,213,230,203,253,117,9,103,21,210,255,191,0,233,8,72,27,55,
16,193,10,237,250,153,246,233,244,93,251,72,7,187,7,239,7,134,1,17,254,170,3,147,17,134,12,33,19,70,25,132,11,198,7,165,255,212,5,14,249,14,6,103,4,185,9,87,253,251,
249,242,254,68,253,40,2,210,9,243,21,160,26,69,23,217,34,172,32,5,19,78,11,96,19,3,10,62,16,81,16,91,2,32,254,106,5,16,4,250,1,67,15,172,13,83,20,227,16,183,
29,187,33,249,36,14,24,95,23,252,21,171,9,89,255,19,8,145,12,45,254,186,248,224,252,13,252,4,1,222,2,84,19,252,18,199,20,50,15,210,23,62,5,220,13,22,18,126,21,41,
15,184,10,141,250,208,248,55,255,71,249,58,252,254,255,190,1,61,15,238,14,37,6,202,11,163,3,72,241,225,1,173,2,109,251,241,249,142,0,145,254,42,3,128,4,186,17,3,36,232,
40,219,34,139,29,234,26,151,13,175,18,161,15,53,11,106,5,191,252,56,243,221,252,254,253,74,3,62,13,253,18,124,19,28,3,40,8,190,14,216,7,26,21,80,23,160,14,85,14,159,
19,149,9,79,19,63,25,190,5,43,8,247,249,163,11,235,6,119,3,128,255,35,17,32,7,36,21,134,24,206,15,123,0,93,252,137,9,229,255,245,239,71,0,171,10,250,245,104,6,232,
2,190,236,190,238,143,244,139,10,164,13,247,252,238,253,9,7,187,1,28,4,193,5,121,248,222,251,39,250,4,244,161,229,217,232,9,229,253,227,17,246,92,4,52,254,85,252,163,5,156,
2,174,9,6,6,220,12,43,21,103,16,221,1,182,2,225,0,156,6,122,15,81,11,248,12,232,13,172,8,155,7,52,14,253,7,112,12,29,25,255,16,152,23,53,25,90,14,85,0,86,
252,52,250,229,255,93,255,37,7,240,252,152,248,34,243,215,246,162,243,202,241,210,0,25,253,154,247,170,244,73,9,58,6,1,255,192,5,200,237,182,222,254,222,199,236,149,240,12,254,147,
246,210,3,228,0,252,3,84,5,154,19,13,13,12,3,33,255,143,251,163,1,57,7,179,6,226,250,218,248,22,245,11,246,177,232,78,254,107,254,29,243,255,223,78,223,0,241,138,251,22,
9,140,249,98,252,228,241,198,244,179,2,10,5,181,0,34,250,110,250,97,238,39,10,77,7,49,1,72,254,191,0,23,3,168,7,116,15,64,13,142,27,134,13,41,254,182,247,215,0,182,
7,116,251,240,246,51,241,20,254,167,4,194,12,24,9,5,14,242,8,234,251,27,7,6,9,239,10,227,252,197,3,229,15,221,21,90,18,186,14,93,23,13,15,57,255,161,248,9,4,72,
16,156,13,105,15,58,0,2,5,188,5,105,11,71,16,177,17,127,10,108,253,143,254,30,9,113,20,139,16,6,13,157,20,214,22,112,24,225,11,2,22,63,25,230,31,180,18,139,22,191,
16,68,11,89,24,132,19,60,21,245,9,211,4,141,7,188,15,43,13,98,12,157,8,57,3,122,8,84,11,96,12,249,15,194,13,90,11,214,8,218,10,90,249,153,247,62,249,146,244,253,
244,222,5,192,5,45,3,158,1,230,6,124,6,86,255,93,251,13,0,94,3,45,254,188,245,142,246,117,248,193,253,242,9,101,7,209,2,30,253,191,244,26,252,244,9,79,20,48,4,69,
0,162,248,150,245,51,238,116,234,196,230,110,236,5,242,94,241,126,240,30,236,135,239,83,239,84,241,210,237,191,247,175,0,241,253,21,252,181,247,179,238,144,234,118,240,56,241,131,246,237,
233,60,228,12,236,57,250,157,2,68,4,14,8,13,254,62,251,112,239,253,235,209,243,38,253,222,242,193,236,189,234,63,245,69,240,54,249,85,248,4,5,26,5,254,255,186,250,176,1,119,
248,86,252,183,255,150,3,198,252,154,249,13,245,173,248,49,246,226,250,122,247,82,253,55,249,38,250,72,245,221,251,102,5,52,16,64,5,80,254,221,253,118,247,8,249,26,244,119,241,14,
233,84,237,87,245,10,249,238,248,50,242,19,243,120,243,61,240,33,239,152,234,112,231,17,238,24,246,139,246,65,251,161,243,38,241,3,239,198,235,111,242,110,248,40,255,246,248,124,2,74,
6,8,14,92,16,215,5,28,246,86,248,142,247,189,242,74,7,156,0,106,250,89,3,150,253,215,2,137,13,76,5,159,253,241,255,182,246,155,245,29,247,237,247,226,252,189,1,178,1,47,
244,249,245,37,250,10,253,186,246,16,241,144,238,39,247,112,249,143,247,129,247,195,253,4,253,44,252,25,251,199,252,24,245,206,244,20,245,220,0,58,3,11,2,208,251,124,253,158,1,24,
10,78,9,133,13,51,17,3,15,36,10,35,3,90,0,167,3,43,1,47,255,46,1,160,4,219,1,60,0,157,6,192,13,164,13,220,17,93,17,198,6,46,255,50,254,82,3,214,1,88,
6,230,5,93,0,127,10,42,6,90,255,213,254,128,252,227,254,169,0,172,244,241,242,118,242,251,232,225,237,119,237,101,236,182,245,78,252,197,246,165,242,234,242,63,243,48,248,240,243,140,
245,32,244,111,250,54,4,123,10,98,10,31,5,157,6,120,253,113,253,27,253,46,251,18,251,175,255,48,4,167,6,126,255,151,251,162,245,78,244,222,246,233,3,112,8,37,2,94,254,225,
251,241,245,163,245,129,240,105,239,135,235,197,238,152,239,213,240,87,244,12,246,16,247,134,244,73,242,147,238,34,239,57,240,210,238,2,251,26,252,54,0,191,1,19,1,40,0,185,7,128,
6,161,5,77,252,152,0,228,0,100,2,162,8,216,7,138,2,163,12,226,14,227,13,91,9,219,1,13,7,225,7,214,5,5,253,57,248,25,244,65,246,41,249,101,252,153,253,20,254,72,
4,74,4,21,3,248,0,251,1,81,2,29,1,93,2,233,253,118,252,183,253,198,1,65,1,219,5,186,11,185,18,215,24,178,22,62,22,32,20,94,17,98,10,118,5,162,255,183,2,55,
5,138,8,150,7,102,10,125,9,161,8,252,5,236,6,229,2,55,0,117,249,51,254,244,254,76,255,21,2,101,2,68,7,14,7,164,2,43,252,90,247,43,249,52,253,116,255,196,11,22,
12,144,15,44,10,18,6,135,7,54,8,59,255,97,255,142,2,56,2,97,4,164,8,112,9,190,8,48,6,246,10,45,7,100,7,190,5,24,4,67,4,142,6,167,2,235,253,127,242,11,
243,52,248,93,254,76,253,175,251,5,249,232,246,73,246,56,252,51,255,41,3,106,3,118,2,239,249,70,244,249,243,226,238,116,236,83,236,126,236,199,236,118,234,49,238,156,239,181,243,41,
249,187,252,255,252,187,5,246,2,108,255,248,248,141,243,46,233,162,226,157,226,4,238,75,243,45,243,143,249,185,253,152,4,64,1,30,6,214,7,106,10,136,4,237,3,16,0,250,248,112,
244,110,241,126,244,10,244,47,250,79,246,175,253,234,253,14,4,150,255,207,251,121,249,129,252,54,251,13,240,241,244,180,233,155,239,165,234,96,247,158,240,111,241,59,235,48,235,182,234,50,
240,123,244,203,249,118,255,202,253,170,4,196,4,49,5,50,6,163,4,236,0,145,255,131,3,199,248,42,251,178,253,199,255,97,251,65,5,197,254,2,3,16,246,181,246,51,244,88,253,160,
248,53,252,24,254,187,244,255,244,145,248,76,244,96,245,219,250,131,246,32,252,125,3,163,0,21,253,111,2,7,1,125,3,131,3,104,254,211,0,163,254,186,253,79,252,81,7,190,253,255,
2,53,1,16,0,224,1,107,0,230,1,228,255,236,12,230,254,230,6,23,2,229,1,173,249,128,2,133,254,169,250,128,0,70,244,7,254,46,3,150,8,123,2,59,8,204,4,226,3,105,
11,68,3,65,12,111,11,59,12,175,8,198,19,214,13,7,14,25,17,31,7,195,9,147,16,159,15,180,14,226,17,91,15,117,10,132,19,79,10,193,8,160,7,65,4,35,255,57,8,209,
254,236,251,89,0,218,252,122,251,103,2,70,0,224,249,199,255,247,251,64,248,199,252,93,246,128,242,190,241,17,242,2,235,3,242,108,234,9,238,243,240,107,242,159,239,151,244,55,244,178,
242,114,1,158,1,99,2,86,3,65,253,11,255,226,1,59,0,163,255,157,7,210,7,125,12,222,18,160,20,123,18,190,19,220,10,29,3,101,8,203,2,170,4,11,16,22,20,90,17,72,
19,44,15,7,16,40,13,1,11,39,11,184,15,205,12,7,13,47,17,237,17,14,18,221,26,163,21,219,16,12,18,194,9,5,5,76,7,29,0,207,250,6,254,47,6,184,4,53,8,160,
1,169,254,215,2,71,3,156,0,109,9,76,3,188,1,7,8,105,4,113,1,100,5,84,1,10,0,189,5,27,5,236,2,162,8,191,10,88,10,147,8,248,10,249,5,129,10,196,255,72,
252,170,6,236,3,17,4,119,11,19,8,110,8,63,8,135,5,158,255,205,5,216,9,124,12,245,15,176,16,252,13,41,12,100,12,223,12,117,16,197,14,227,17,84,19,152,18,213,16,14,
21,197,19,106,18,78,22,23,16,119,14,234,20,22,24,48,16,31,22,163,20,64,15,25,17,40,10,66,5,179,7,196,1,229,252,60,254,217,0,64,1,175,6,57,11,232,9,243,8,157,
5,35,253,59,4,100,3,222,251,210,1,42,1,20,253,184,252,198,253,97,254,127,4,57,5,89,6,101,11,79,9,111,5,11,3,119,4,191,1,194,8,4,10,120,0,201,2,15,2,180,
254,132,254,167,1,30,255,170,1,150,1,191,6,50,5,207,1,141,254,126,255,35,252,39,251,230,249,244,249,121,245,251,249,121,247,199,250,12,253,147,255,66,255,78,254,47,250,69,247,178,
250,49,252,77,251,251,255,169,3,4,4,109,1,220,255,30,251,243,0,128,1,168,252,65,252,151,249,154,247,102,250,130,254,213,0,113,4,50,254,235,255,90,2,74,255,63,254,15,254,144,
1,139,253,224,0,32,0,247,250,34,252,22,255,49,255,151,4,101,10,148,6,7,8,164,5,231,4,164,7,87,3,44,1,230,253,201,254,18,249,184,247,246,244,255,246,149,247,178,251,184,
252,143,254,42,253,191,248,185,250,211,252,94,254,156,1,160,2,72,1,250,2,99,2,43,0,232,255,32,5,63,4,197,9,188,12,196,10,24,10,37,11,131,8,134,10,236,9,245,10,129,
9,44,10,67,9,18,15,133,23,193,27,145,27,125,27,94,19,205,17,26,18,1,16,171,12,214,17,194,19,122,26,54,26,86,22,85,18,94,17,0,17,95,21,179,20,94,15,154,11,84,
13,192,10,170,9,46,11,48,11,254,10,53,15,71,13,195,11,208,13,149,11,39,9,33,11,132,9,59,5,26,4,187,2,219,1,69,2,186,254,70,255,26,1,249,5,43,9,78,14,46,
15,19,10,142,6,87,3,74,2,94,2,7,255,88,253,7,253,126,252,39,250,203,250,236,251,163,252,225,253,239,252,214,252,125,254,237,252,131,253,75,0,163,0,227,2,135,5,104,6,55,
6,37,4,162,3,155,0,231,255,59,2,105,2,252,2,136,6,157,9,141,9,178,5,196,2,174,4,126,0,179,0,3,253,162,246,234,240,155,237,161,233,177,237,242,238,209,240,191,241,196,
242,159,243,255,241,238,235,92,235,224,230,250,232,38,230,155,229,232,226,61,228,82,228,76,229,223,229,246,231,8,229,123,230,173,230,226,229,45,228,74,229,161,229,224,225,66,226,156,225,240,
222,191,222,170,219,29,218,41,222,242,225,197,225,68,223,48,223,205,224,251,224,184,222,136,222,205,217,219,216,247,218,68,224,63,226,51,227,111,224,186,226,108,229,46,231,207,229,57,228,103,
228,66,229,224,229,215,236,51,239,238,237,166,236,198,236,81,240,180,241,44,240,218,238,109,240,158,239,197,241,236,240,69,242,186,241,227,244,105,247,8,246,34,246,42,246,190,248,230,251,22,
253,32,249,126,247,240,244,148,246,185,246,228,245,225,243,22,247,136,250,110,2,122,8,73,11,163,4,7,3,32,0,208,0,242,2,62,6,111,5,90,0,140,255,62,0,242,251,98,251,172,
252,116,254,231,251,158,253,86,253,24,255,108,254,35,1,173,254,25,251,97,250,118,248,123,249,42,248,78,244,184,243,69,248,198,247,160,250,7,253,80,254,237,0,68,1,88,255,12,251,104,
250,178,248,131,243,150,244,13,245,209,247,251,253,216,2,224,5,173,10,48,9,184,2,9,0,195,252,146,255,198,254,164,249,22,245,242,248,50,251,231,249,175,248,24,249,240,252,195,2,10,
8,80,0,59,253,23,252,249,254,81,2,124,4,12,3,240,0,48,251,221,247,176,249,210,253,135,249,9,255,73,5,141,7,79,4,67,1,246,254,81,2,162,3,233,6,107,6,172,4,215,
7,231,6,138,5,73,4,54,2,220,1,106,0,135,2,88,2,141,0,227,1,221,3,203,1,23,4,175,5,137,6,75,8,188,9,88,6,155,4,234,3,181,1,174,250,122,249,196,249,37,
254,209,0,22,4,179,4,96,6,165,7,152,10,203,11,88,10,250,8,218,7,190,5,201,3,177,253,254,249,152,247,96,249,54,249,110,254,239,1,168,3,10,5,203,2,3,3,62,4,34,
4,210,1,100,1,230,2,249,5,34,7,204,8,167,11,103,10,141,4,192,5,215,8,176,9,152,9,33,9,22,6,109,7,70,8,113,9,196,5,176,8,68,6,61,8,87,13,89,12,34,
8,112,7,85,11,66,17,17,18,28,18,49,15,97,12,149,10,112,9,192,5,27,6,40,4,22,4,154,2,69,0,161,252,84,253,138,255,130,2,76,3,132,5,214,1,109,255,131,5,41,
9,186,5,247,3,58,1,143,253,42,251,165,1,23,2,96,254,15,254,118,1,224,4,25,10,97,8,188,5,35,0,130,253,136,252,232,253,226,1,12,3,91,2,6,1,23,0,59,0,47,
250,47,249,175,249,219,249,107,247,208,248,209,247,51,248,26,254,195,5,80,6,58,2,190,1,93,4,202,4,241,4,184,5,9,6,45,7,167,6,157,5,118,5,28,254,86,254,183,254,170,
1,173,1,152,255,220,254,10,254,48,255,108,0,80,2,53,2,9,3,160,0,49,249,38,247,247,248,40,253,219,0,99,1,232,254,63,251,204,251,110,252,156,251,199,248,184,246,149,247,176,
253,176,253,89,1,223,255,120,3,175,3,186,6,231,4,223,0,97,249,100,248,177,245,96,247,102,245,57,250,181,251,87,253,202,252,201,251,71,250,241,250,63,251,83,252,108,253,240,254,65,
253,142,255,0,4,50,8,10,7,174,9,225,3,216,253,90,253,154,1,66,3,79,0,32,250,156,247,212,249,165,254,104,1,142,0,199,253,182,252,192,253,168,1,140,6,79,7,131,2,126,
2,8,8,33,10,174,8,240,8,171,9,87,9,136,6,44,7,181,9,240,11,100,11,167,16,29,15,80,13,63,10,101,11,119,12,121,11,64,11,27,10,115,11,53,12,114,11,125,9,187,
7,136,4,91,4,226,5,213,4,221,3,186,2,126,4,149,7,9,8,215,7,20,4,211,2,49,252,171,248,50,248,88,250,87,249,249,248,240,247,227,248,252,250,253,254,29,1,227,0,19,
255,19,2,3,3,163,6,29,4,98,5,170,2,246,255,117,254,68,1,124,4,101,6,50,4,119,5,133,3,102,255,238,253,122,254,22,253,246,254,169,255,103,2,240,5,85,11,253,11,118,
11,193,12,125,9,191,5,212,3,126,3,55,4,214,5,250,5,146,2,107,1,210,1,130,8,182,9,129,8,97,4,0,2,186,1,155,4,162,6,19,5,221,3,31,3,80,4,4,8,201,
10,60,7,47,3,43,4,3,8,65,10,11,10,173,7,65,8,212,6,220,3,252,2,220,1,141,0,33,0,98,0,73,1,86,0,49,254,224,254,98,255,119,2,68,1,181,0,247,0,232,
3,162,9,17,12,96,13,17,17,135,19,103,22,125,25,107,25,40,21,132,19,106,20,16,20,84,19,165,19,108,16,234,13,36,15,225,16,202,18,116,17,11,13,219,10,171,11,179,12,222,
12,90,12,12,12,67,9,44,6,127,2,85,1,199,1,211,4,144,5,119,6,21,5,59,9,145,7,39,8,111,5,221,0,197,253,232,253,84,254,133,254,109,253,28,255,116,253,159,253,189,
254,33,254,171,253,79,0,209,1,184,3,67,2,135,255,123,255,37,254,233,252,49,250,23,246,12,242,133,243,103,246,88,247,158,246,16,246,198,247,129,250,116,0,4,2,27,0,209,253,146,
250,65,249,50,251,211,253,140,253,69,250,145,249,96,248,249,248,30,248,197,249,50,251,66,252,25,251,100,252,159,248,108,243,243,238,14,241,130,243,243,244,21,245,90,246,200,246,63,248,179,
248,37,244,203,240,185,240,36,241,12,242,51,244,34,247,102,246,5,245,27,247,124,245,1,243,72,239,77,236,215,237,180,240,54,241,127,242,215,242,99,245,180,245,160,247,176,248,61,250,243,
248,60,249,200,246,51,247,245,245,19,247,248,246,64,247,217,244,54,244,60,244,108,245,196,241,175,240,8,243,151,246,228,247,105,250,233,250,217,252,106,250,225,249,230,247,86,248,170,249,95,
251,81,254,94,254,57,254,219,255,3,1,21,2,86,2,140,3,210,3,199,7,74,9,237,7,191,5,119,5,177,2,114,3,186,4,138,6,237,7,196,8,232,8,61,6,4,5,76,5,216,
6,98,6,176,3,170,3,174,3,243,6,170,12,87,13,143,10,30,5,165,5,167,6,187,8,80,12,24,12,234,12,168,14,115,16,30,17,224,11,71,9,158,9,23,9,252,7,8,7,57,
5,86,8,143,13,173,16,152,15,121,13,186,13,135,14,159,11,14,10,132,2,252,252,254,252,238,2,64,6,232,5,59,1,38,1,154,0,181,1,173,0,130,0,138,1,169,1,61,3,64,
2,163,3,59,3,192,1,25,2,194,0,203,1,98,2,158,2,198,3,150,6,88,4,38,4,158,1,40,1,231,254,138,254,109,254,22,0,218,255,92,255,44,1,17,2,214,1,159,1,217,
0,57,1,177,255,24,255,151,254,170,252,74,252,44,249,64,248,190,246,157,247,51,247,58,250,88,252,54,253,38,252,245,251,65,253,110,252,215,254,81,254,124,254,109,253,96,252,38,253,24,
251,210,249,222,250,104,253,177,254,36,0,103,255,168,255,237,253,3,254,27,252,224,246,7,243,54,243,164,245,175,249,235,249,163,252,27,252,149,253,194,254,179,252,80,251,230,250,159,252,142,
252,145,254,58,0,244,0,236,3,240,6,25,6,151,3,221,4,241,4,89,6,222,6,17,10,128,9,237,5,113,3,109,1,149,3,239,4,38,4,162,3,246,1,44,1,24,0,97,253,124,
249,46,245,26,242,189,243,224,246,179,249,99,251,99,250,250,251,8,254,246,254,194,255,80,255,19,254,34,254,233,252,65,249,125,246,176,241,146,240,6,241,106,242,231,241,62,239,159,237,105,
238,180,240,32,243,230,241,110,241,185,240,223,240,103,239,90,240,121,239,235,240,193,244,175,248,78,250,223,250,66,251,236,251,12,253,136,253,230,253,175,254,226,254,0,255,247,254,104,253,242,
252,31,252,1,251,82,252,141,253,205,0,99,2,178,1,232,3,59,2,82,1,200,0,231,0,1,1,52,254,157,253,208,255,160,254,99,0,227,0,143,0,79,255,84,0,183,255,100,255,1,
253,143,252,80,252,216,253,80,255,125,254,15,253,137,252,31,253,237,254,97,255,103,254,189,254,75,0,111,1,226,2,47,1,255,253,242,250,59,252,93,253,203,253,84,255,98,252,110,249,111,
247,67,248,29,250,174,249,2,248,8,247,116,249,6,253,141,0,202,255,31,255,187,252,64,251,109,249,241,248,81,249,10,251,36,251,253,252,224,251,32,251,213,250,218,250,195,249,70,248,176,
243,233,242,206,242,172,244,194,245,250,246,134,245,154,244,65,245,77,245,162,245,252,247,106,248,21,250,141,249,88,249,244,248,205,247,230,246,143,245,168,243,80,243,242,244,138,244,58,245,207,
244,151,246,78,247,221,247,165,249,182,249,46,247,111,249,57,250,197,251,109,251,219,251,101,249,35,248,2,246,100,247,19,245,112,246,78,248,14,251,86,252,92,253,9,253,196,253,4,254,132,
254,221,252,182,251,152,249,238,250,158,253,130,255,59,255,159,254,50,253,248,254,162,254,244,255,171,255,84,255,46,255,219,254,95,0,80,4,186,5,100,6,70,7,8,9,141,9,31,11,221,
12,41,15,72,16,151,17,130,20,48,21,175,21,105,20,81,19,142,17,189,17,178,18,200,19,219,19,23,22,188,25,179,27,124,28,191,24,56,20,64,16,65,14,5,14,102,13,51,14,19,
17,141,20,60,23,162,23,125,22,54,21,243,19,92,20,44,19,81,18,179,16,174,16,108,17,27,19,128,17,184,16,198,12,145,11,166,13,60,13,201,11,5,11,35,9,249,8,146,7,126,
8,136,5,48,1,28,255,90,255,58,253,181,252,212,249,233,250,113,251,154,254,136,255,38,255,52,254,231,253,190,252,154,251,40,249,29,252,220,253,131,2,68,4,177,3,35,2,144,2,51,
1,13,0,59,254,183,253,124,254,125,255,31,1,32,1,124,0,199,1,251,2,242,2,5,2,69,1,176,2,126,4,57,4,189,4,169,3,229,3,108,6,11,8,134,8,197,4,162,1,1,
1,25,3,232,4,0,6,224,5,13,6,122,8,138,10,246,9,3,8,97,5,74,5,39,5,45,6,38,6,83,6,100,6,55,6,152,5,77,4,123,3,242,2,87,2,70,0,65,254,171,
251,51,250,21,249,27,250,157,251,197,252,163,252,36,249,108,246,184,242,36,240,29,241,93,241,174,243,244,247,116,249,207,252,69,254,49,254,234,250,205,249,127,249,93,249,17,248,56,249,96,
249,132,249,118,252,15,254,56,253,120,252,72,251,20,251,234,249,196,249,255,246,143,245,177,245,119,248,222,249,65,251,39,250,72,248,9,247,145,247,115,248,248,245,17,244,87,243,157,244,119,
247,209,246,247,245,138,243,228,240,168,240,148,243,27,247,106,247,204,246,160,247,97,246,79,247,255,245,49,245,136,244,79,247,150,249,234,250,16,252,108,249,27,248,110,245,192,245,1,247,13,
247,98,249,252,249,34,253,158,254,36,255,32,254,203,250,233,248,241,249,187,250,223,250,229,251,146,250,108,249,193,248,5,250,60,251,214,251,38,252,149,251,229,251,34,252,138,251,26,251,78,
250,192,250,202,252,27,255,15,255,174,253,241,251,231,252,187,254,247,253,66,254,16,252,70,252,87,0,49,3,44,4,229,1,208,0,184,255,66,0,70,255,218,251,16,250,17,252,223,254,243,
255,183,253,6,251,13,247,127,245,218,245,10,247,62,248,189,250,183,252,98,255,129,254,41,254,2,254,143,253,80,253,28,255,35,253,114,252,100,250,97,250,78,251,186,254,81,255,181,1,48,
1,47,3,29,3,153,2,101,1,16,2,30,2,130,3,102,2,90,2,240,0,69,1,188,255,150,255,166,254,158,254,156,254,207,254,205,255,224,1,147,5,87,7,164,7,129,8,222,5,176,
3,179,4,200,5,138,4,198,4,82,6,192,6,29,9,159,9,128,9,139,7,61,6,101,4,130,2,240,254,246,253,174,253,199,253,239,254,38,0,213,0,104,0,37,1,176,1,0,1,5,
1,224,1,117,0,143,1,184,2,8,2,234,2,220,0,201,254,199,254,27,253,76,251,71,251,102,250,177,251,135,251,236,252,179,250,125,249,119,247,17,247,190,245,234,247,10,249,133,248,158,
248,47,248,135,249,241,249,203,251,239,251,141,251,222,251,164,254,209,0,15,1,77,0,110,255,247,254,73,255,49,0,0,255,171,254,10,0,166,3,29,6,153,8,9,8,17,8,2,5,85,
6,72,6,60,5,17,3,240,1,204,3,100,6,202,7,37,7,14,7,105,7,40,9,42,10,249,9,3,8,118,8,13,9,129,10,156,12,136,12,167,11,105,11,56,13,218,12,206,11,161,
9,241,9,102,10,202,10,175,13,139,14,106,15,199,14,165,12,3,13,60,12,21,12,152,12,109,11,87,11,217,9,192,10,251,10,247,10,130,11,122,12,123,10,40,11,228,10,177,10,251,
9,124,9,101,8,245,7,25,8,4,8,156,7,170,8,0,12,215,11,7,10,75,8,174,7,67,11,86,14,226,14,149,12,29,11,169,12,117,13,167,13,199,11,78,8,4,7,31,7,181,
8,193,8,50,7,83,7,106,7,111,9,243,8,29,7,57,4,153,1,247,0,67,3,15,4,95,4,2,3,249,2,117,2,37,2,41,2,21,2,24,3,188,3,153,6,69,5,204,5,76,
5,87,4,203,4,195,5,138,7,205,8,99,7,4,8,126,7,100,8,192,8,65,9,121,9,178,8,141,8,246,9,250,9,120,12,160,15,42,18,250,19,27,21,153,20,185,16,0,13,67,
9,132,5,197,5,67,7,54,6,86,6,111,7,125,10,197,11,81,13,87,12,159,11,30,9,41,10,92,7,40,6,74,5,178,6,55,9,255,10,83,11,160,12,125,12,40,14,211,14,3,
16,146,16,143,15,186,15,81,16,217,14,90,14,196,12,223,11,219,10,66,12,223,12,79,12,118,10,185,9,181,9,38,11,253,11,231,11,1,11,116,8,30,7,128,6,54,5,148,4,112,
3,197,1,37,3,55,5,141,7,238,7,84,6,166,3,72,1,102,0,117,0,32,0,22,254,66,252,48,252,190,252,164,252,106,250,55,249,227,248,94,249,170,251,230,251,154,251,10,253,119,
255,75,1,227,2,125,1,119,255,184,252,77,253,95,253,19,254,22,254,220,253,228,254,253,0,131,2,218,2,66,1,157,1,237,1,19,3,177,2,175,1,106,1,53,255,232,254,85,255,238,
252,69,251,236,249,203,249,253,250,67,252,209,253,40,253,195,251,121,250,252,250,16,251,95,252,221,252,97,254,182,252,71,251,13,249,181,248,161,247,95,249,42,249,23,250,71,248,85,246,227,
243,11,243,1,244,185,247,33,249,154,250,15,249,0,248,217,246,103,248,141,248,103,246,235,242,28,240,8,237,230,235,99,234,156,234,229,234,219,235,131,237,95,236,73,233,8,232,60,231,134,
232,118,233,88,234,168,234,188,234,47,237,33,239,195,239,110,238,212,235,16,233,139,232,125,231,130,232,131,233,91,233,238,232,162,232,167,231,184,229,72,230,217,230,192,231,134,230,56,229,45,
227,82,226,184,227,128,228,38,229,90,229,87,229,80,228,157,226,83,227,201,227,197,228,216,229,169,230,141,230,148,229,26,228,45,227,146,226,57,226,93,227,35,228,247,230,5,232,166,231,75,
231,110,232,89,233,115,233,87,232,91,232,60,233,191,234,134,235,49,236,110,234,247,233,193,232,130,233,181,233,174,235,231,236,176,239,254,239,78,240,132,238,22,238,7,236,17,237,235,237,237,
240,23,243,68,245,210,245,169,245,144,243,161,243,230,241,196,241,18,242,163,242,132,243,112,244,201,245,254,246,105,248,179,250,235,251,7,252,209,251,76,250,33,248,160,247,93,247,217,246,53,
247,9,246,129,247,122,248,52,250,124,251,159,251,27,252,28,253,106,253,134,254,89,253,54,252,98,251,140,251,91,252,53,253,225,253,196,254,36,0,251,2,83,4,62,4,222,2,225,0,86,
255,80,255,112,0,255,1,242,3,237,6,164,8,253,8,110,9,164,8,144,7,173,7,210,8,85,10,111,10,71,10,45,11,144,11,176,12,208,13,247,12,201,12,87,12,111,13,125,14,173,
13,28,12,215,9,73,8,209,9,216,11,62,13,2,13,132,13,176,13,165,14,172,14,160,13,185,10,242,8,173,7,58,8,188,7,172,8,52,9,78,11,186,10,242,10,32,10,61,9,217,
8,93,8,110,7,118,7,225,7,169,9,147,10,179,11,226,11,140,11,98,9,16,7,124,5,18,6,127,7,49,10,15,12,83,12,6,12,31,11,57,11,209,10,255,8,240,6,54,6,47,
7,236,8,120,9,101,9,254,8,245,7,201,7,101,7,65,7,94,5,190,3,181,2,12,1,227,255,186,254,211,254,61,255,33,1,54,4,59,6,49,4,134,3,60,2,58,2,203,1,116,
1,115,1,35,1,245,0,72,1,158,1,28,2,49,3,186,3,59,4,181,2,107,0,248,253,88,253,9,253,168,254,186,253,35,253,134,254,210,255,100,1,7,3,131,3,213,0,141,254,147,
252,60,252,36,252,96,253,72,253,88,252,82,251,163,250,23,251,231,251,14,253,103,252,247,252,207,254,5,0,51,2,245,2,81,2,88,4,215,6,241,8,23,12,131,11,135,13,253,12,24,
13,147,10,249,7,0,8,81,7,68,8,86,8,22,6,240,3,245,1,87,2,139,4,253,4,216,5,230,5,236,3,188,2,218,1,88,2,170,0,223,1,173,1,220,3,189,3,122,2,0,
2,157,0,187,1,143,2,147,4,8,6,139,4,116,3,41,4,63,3,61,6,180,8,235,10,131,11,221,12,210,12,93,12,178,11,16,12,206,10,11,11,106,11,69,12,236,12,32,13,202,
12,75,12,51,12,13,13,67,12,160,11,165,10,7,10,97,7,125,7,66,7,53,9,126,12,46,16,72,17,197,15,16,12,85,11,251,10,147,11,100,10,5,10,238,9,28,11,253,11,162,
13,100,14,51,16,192,17,42,18,234,16,246,14,231,13,105,11,194,10,5,13,187,14,255,16,20,16,16,16,68,16,105,15,115,14,79,13,76,11,68,9,195,8,210,7,196,7,234,6,88,
7,149,6,163,6,87,7,3,8,187,9,161,9,51,9,48,7,237,7,247,7,6,8,108,7,97,6,92,5,38,5,42,5,72,6,49,6,120,7,128,7,195,7,6,6,133,3,203,2,152,
2,249,1,85,1,142,255,81,254,244,254,180,255,4,1,32,0,26,255,54,254,122,255,55,255,102,0,25,255,222,252,64,251,180,253,136,254,57,1,76,1,171,1,57,0,31,1,49,1,33,
1,17,0,135,0,68,0,232,0,236,255,187,254,211,253,6,253,50,253,11,255,52,255,85,255,20,254,132,253,241,251,194,250,170,249,60,249,208,248,123,251,143,253,146,254,155,254,223,252,130,
251,1,250,109,249,67,249,68,247,126,246,178,246,22,248,81,251,9,254,35,255,179,253,236,251,246,250,120,250,85,248,128,245,189,240,44,238,58,239,71,242,216,245,228,247,57,250,207,250,8,
251,134,250,99,249,209,246,199,245,217,245,14,247,36,247,85,246,27,246,41,246,6,247,49,248,90,248,92,249,121,249,33,251,146,251,6,251,67,249,191,247,26,249,212,250,98,252,210,252,249,
250,5,250,183,250,85,251,129,252,212,252,161,252,179,250,152,250,46,251,9,252,117,252,232,252,160,252,181,250,7,248,222,246,255,244,125,245,175,247,58,250,161,251,167,252,159,253,209,253,106,
254,217,255,7,1,101,2,135,1,46,2,87,1,51,2,222,3,167,5,168,5,81,6,38,6,61,6,84,5,80,3,143,1,169,0,231,0,62,2,4,2,20,2,199,0,226,255,241,254,199,
253,213,252,77,251,158,249,103,249,88,251,110,254,251,0,71,3,93,4,226,3,211,3,70,4,135,2,84,0,78,255,57,0,60,1,73,1,47,1,245,0,160,1,48,2,174,1,30,255,3,
254,229,252,26,254,134,255,43,0,211,0,1,1,93,0,117,0,206,255,81,255,75,255,187,254,37,0,123,255,134,255,167,254,35,253,243,252,209,253,223,253,4,254,21,253,123,253,14,253,149,
254,58,255,83,0,238,254,221,253,122,253,215,253,84,255,23,0,45,0,8,0,76,255,95,255,211,254,231,253,20,252,142,251,239,251,13,252,109,252,21,251,55,250,124,250,233,251,234,252,153,
252,36,251,46,251,74,250,71,251,175,251,124,251,72,251,167,251,30,252,67,253,60,253,238,253,7,253,6,253,120,253,139,254,109,254,78,0,196,0,141,2,244,2,174,1,243,254,14,250,90,
246,119,246,23,248,219,250,64,254,175,0,15,1,40,2,214,2,11,2,104,0,115,255,116,255,113,255,209,255,255,0,248,0,81,0,232,0,28,1,167,1,133,1,79,0,35,254,114,253,12,
255,198,0,157,2,149,2,53,2,210,0,227,255,154,255,194,255,110,0,150,1,14,4,51,5,187,3,159,2,17,2,93,1,66,2,23,3,112,3,99,2,53,2,59,4,127,5,229,6,147,
7,47,6,99,5,136,4,28,5,206,5,172,6,78,8,15,9,1,10,41,11,35,11,185,10,118,10,255,11,30,14,154,16,20,18,29,19,132,18,138,17,2,17,110,16,17,15,105,14,240,
12,147,12,51,11,117,11,126,10,31,10,242,9,84,9,117,7,245,5,102,4,220,3,119,3,79,5,248,6,197,8,120,8,144,8,47,8,138,7,185,5,39,4,58,2,236,0,49,0,2,
1,0,1,13,0,74,255,165,255,191,255,206,255,11,255,16,253,105,251,201,250,155,250,87,250,83,249,104,248,246,247,18,246,231,245,229,243,228,241,215,240,68,240,178,240,234,241,73,243,226,
244,116,244,190,244,76,245,69,246,205,246,42,247,51,246,234,245,130,244,69,243,205,241,92,241,157,241,27,243,213,244,159,247,55,249,49,250,174,250,231,250,106,251,173,251,204,251,18,251,245,
249,113,249,130,249,167,250,39,251,97,250,71,250,30,250,177,250,158,250,237,250,6,252,237,251,223,252,165,253,201,252,216,251,114,251,129,250,136,250,182,250,40,251,83,251,51,252,11,253,165,
253,42,253,230,252,178,251,2,252,148,253,220,253,146,252,35,251,166,248,103,248,238,248,185,250,247,252,91,255,101,255,16,0,187,255,121,255,237,253,123,254,218,255,182,0,247,0,206,255,111,
254,2,255,21,0,89,0,117,0,79,0,202,255,91,254,88,253,89,252,6,252,20,251,139,250,198,251,141,253,16,255,138,0,155,0,1,0,46,254,248,252,152,252,28,253,121,253,50,255,137,
255,197,255,224,254,233,254,241,253,93,253,126,252,213,251,160,250,147,250,98,250,97,250,205,250,174,250,73,250,145,249,185,248,38,249,40,248,173,246,169,243,74,240,123,238,248,238,248,240,197,
242,72,243,3,246,146,248,129,250,108,252,51,252,233,250,62,250,94,249,180,250,225,249,199,248,109,247,16,246,30,246,84,247,14,248,46,249,79,250,1,251,86,251,208,251,152,251,52,250,163,
248,55,248,2,248,80,248,102,249,86,249,71,249,204,248,25,247,179,246,225,245,155,245,88,245,65,247,209,248,142,250,126,252,46,254,13,254,141,254,237,253,195,252,180,249,73,248,183,247,87,
247,225,248,209,250,231,250,119,253,204,254,221,255,97,254,66,253,211,251,91,252,129,252,166,253,127,253,151,251,58,250,120,249,239,250,237,251,170,252,66,253,30,254,55,255,185,1,107,2,189,
2,189,1,245,0,102,0,6,255,84,253,50,252,191,250,158,251,174,252,245,253,130,253,182,254,93,255,5,0,54,255,43,254,119,251,130,249,75,248,40,249,131,250,124,252,101,254,103,0,189,
0,255,1,4,2,135,0,178,255,38,0,216,0,106,1,228,3,185,6,9,8,129,8,53,9,53,9,81,8,205,6,205,4,168,2,0,2,193,2,249,2,170,3,196,4,68,5,89,5,255,
4,195,4,187,4,180,5,115,7,123,9,69,12,183,13,175,14,122,14,151,15,210,15,183,16,179,15,104,14,252,13,231,14,61,15,4,16,184,15,219,14,123,13,162,13,135,13,104,12,209,
11,159,12,253,12,242,13,30,14,107,13,221,11,128,10,197,10,25,11,33,11,123,11,35,11,118,9,251,7,244,5,51,4,199,2,133,2,21,4,16,6,219,6,125,7,24,6,62,4,68,
2,50,2,63,1,121,0,69,0,31,1,105,1,230,1,42,1,179,0,76,255,254,253,127,253,237,253,140,254,204,255,64,0,56,2,147,2,155,3,158,2,82,1,206,0,145,0,92,0,234,
1,239,0,71,0,118,255,253,255,84,255,227,254,250,253,177,254,23,255,3,1,141,2,242,1,222,255,105,254,19,254,175,253,245,253,234,254,126,255,138,255,186,0,173,1,103,1,138,255,12,
254,22,253,123,252,200,252,113,253,23,254,21,0,10,2,188,3,21,3,179,1,123,0,33,0,241,255,20,0,12,255,13,253,184,252,2,254,201,255,226,0,57,2,132,2,113,2,213,3,139,
5,161,6,215,6,175,5,129,4,11,3,49,2,230,2,133,3,34,3,85,3,55,3,152,3,24,3,68,3,221,3,222,3,36,4,80,4,187,3,150,3,203,3,234,4,207,6,69,6,226,
4,19,2,43,0,128,255,114,0,187,1,158,2,94,2,144,3,22,4,214,5,52,7,99,8,14,9,117,10,238,10,184,10,59,8,100,5,24,3,115,2,146,3,38,5,97,5,150,6,15,
7,33,7,242,6,55,7,141,7,63,7,223,7,83,8,62,8,90,8,4,9,112,10,223,11,140,11,39,10,76,8,168,7,122,7,0,8,26,9,225,8,201,8,107,9,50,9,231,9,255,
9,2,11,53,11,31,12,23,13,228,13,89,14,16,14,180,12,68,11,206,10,150,10,31,10,144,11,247,11,148,13,233,14,43,15,222,15,54,15,134,14,26,14,22,13,95,12,92,11,89,
11,165,12,137,14,5,17,184,18,171,18,200,18,39,17,88,16,68,16,42,15,65,13,189,11,143,10,227,8,183,8,118,9,248,10,191,11,29,14,43,14,25,13,166,10,152,8,247,8,27,
9,243,9,33,10,48,9,45,8,199,6,32,7,44,7,31,8,170,7,103,7,19,6,121,5,153,3,167,3,206,2,36,1,12,2,139,1,5,1,206,255,49,255,40,254,12,254,243,252,211,
251,72,250,127,250,101,251,182,251,77,254,9,0,82,0,118,254,174,253,218,251,178,249,57,249,136,248,200,248,94,249,123,250,30,252,44,251,41,250,84,248,177,247,228,245,136,244,25,243,179,
241,156,242,68,243,56,244,5,245,87,244,76,243,41,241,133,239,149,239,137,240,82,241,205,243,148,246,27,249,38,250,5,250,173,248,159,245,143,245,68,243,206,241,63,241,208,240,248,241,9,
243,47,243,143,244,9,244,184,243,121,243,61,244,110,243,48,243,26,242,23,242,145,240,149,241,97,241,146,242,118,241,200,241,162,242,5,242,34,242,176,241,11,240,65,241,108,244,16,247,48,
247,35,247,208,245,59,244,137,242,144,241,150,240,174,238,135,239,50,239,153,239,97,239,23,239,218,237,188,236,222,235,162,236,199,237,199,237,178,238,158,239,21,241,246,241,86,242,170,241,107,
240,183,238,84,237,144,235,146,236,184,237,203,238,138,241,67,243,245,244,8,244,114,243,171,242,182,243,146,243,134,242,29,241,41,241,180,242,192,243,119,244,228,244,151,243,19,242,41,242,201,
241,25,243,192,244,162,245,255,246,26,249,183,249,30,249,54,249,161,248,137,247,111,248,122,247,2,248,148,247,143,248,56,250,178,250,74,252,169,252,89,251,176,251,167,252,139,254,3,255,176,
0,186,1,9,3,122,3,58,3,230,0,223,255,81,253,222,253,83,253,214,255,71,3,232,6,193,10,134,10,241,8,198,6,106,2,23,2,143,0,229,0,140,0,217,2,110,4,251,6,254,
8,155,10,172,9,246,6,155,5,77,4,216,4,236,6,28,9,20,11,254,11,105,13,164,13,183,12,8,11,4,9,169,5,63,4,142,3,59,5,160,7,114,8,110,9,235,9,123,9,216,
7,225,4,168,3,30,3,114,4,159,6,6,7,52,5,211,3,75,2,142,1,92,1,131,1,54,1,201,2,27,4,154,7,230,9,192,11,235,11,191,11,248,13,25,14,127,14,55,12,41,
9,166,5,243,3,177,3,96,4,67,3,191,3,157,5,65,8,125,10,212,10,242,8,10,7,145,4,133,3,0,4,245,4,147,6,5,8,137,9,221,10,12,10,206,9,89,9,87,10,150,
11,83,11,109,9,14,6,55,4,187,3,52,4,120,7,2,8,188,8,85,9,228,10,96,10,54,9,235,6,192,4,113,2,114,2,73,2,66,3,168,4,105,5,206,6,83,7,60,8,150,
9,139,10,76,11,87,10,179,9,205,8,57,8,4,8,68,8,10,8,9,8,59,7,124,5,255,3,111,2,21,2,241,0,63,0,19,255,180,254,76,254,253,254,152,255,44,0,176,0,252,
254,255,253,58,253,176,252,214,253,68,255,67,0,44,1,207,1,219,2,171,2,93,2,28,2,130,1,209,0,112,255,141,254,67,254,10,255,124,255,148,255,24,255,197,255,29,255,198,253,216,
252,238,251,189,251,59,252,135,253,22,254,149,254,198,253,226,252,40,250,170,247,199,246,87,245,161,245,92,245,198,247,152,249,196,251,252,253,58,255,40,255,203,254,222,252,162,251,27,249,197,
248,239,248,189,250,217,251,104,253,80,254,47,0,18,2,37,4,22,4,219,2,158,0,181,253,204,252,60,253,64,254,179,254,123,254,242,253,246,252,196,251,178,250,206,249,85,248,131,248,254,
247,98,247,150,245,187,243,217,241,172,239,30,239,197,239,113,240,208,241,113,243,31,246,146,248,238,250,159,251,140,251,153,249,226,248,166,249,164,251,60,254,104,0,34,1,104,1,196,0,204,
255,135,252,9,249,16,247,213,246,202,248,2,252,255,253,34,0,156,255,132,0,21,0,84,255,28,254,213,253,156,253,212,253,34,254,239,253,23,254,219,253,228,254,109,255,212,255,248,255,94,
255,65,254,36,253,86,251,171,249,76,248,116,248,69,249,228,249,7,250,121,248,14,247,48,247,123,246,9,247,184,246,204,246,204,245,83,245,48,245,22,245,21,244,184,243,229,243,128,244,164,
245,242,247,46,250,158,251,226,250,179,250,253,248,244,247,6,246,138,245,239,245,62,248,253,249,34,252,198,252,207,252,232,251,101,251,104,250,233,248,179,248,226,249,46,251,57,253,207,253,167,
254,253,254,244,255,96,1,31,1,252,255,0,254,67,251,102,250,79,252,92,255,96,2,194,3,125,3,43,3,222,1,15,0,71,0,79,0,137,255,127,254,28,253,69,252,202,251,198,250,103,
250,49,251,232,254,77,2,25,4,157,3,74,2,114,0,14,255,95,254,166,252,220,250,189,249,72,249,199,249,193,250,44,253,86,1,216,4,249,7,136,9,35,9,226,7,54,6,164,4,195,
3,98,2,105,1,148,1,250,1,91,3,116,4,159,6,37,8,47,10,43,12,27,13,110,13,244,11,197,7,233,3,194,1,190,0,116,255,37,255,144,254,7,0,136,1,252,4,52,6,93,
8,138,8,49,9,222,9,152,9,87,8,138,7,159,5,64,2,108,0,95,255,92,254,249,255,249,0,62,1,144,0,195,255,116,255,119,255,90,255,215,255,142,255,15,0,135,0,137,0,154,
0,0,255,18,253,110,250,47,249,65,250,141,250,123,252,57,254,233,255,64,0,157,1,26,3,227,4,32,5,124,4,220,4,136,5,159,5,238,4,233,4,54,4,220,2,252,2,179,3,204,
4,86,5,124,4,195,2,87,2,0,4,71,5,159,5,171,5,73,5,84,4,50,4,106,1,10,255,99,253,228,252,238,254,84,3,127,7,7,10,31,10,1,10,36,8,180,4,48,2,67,
0,180,0,236,1,177,2,52,3,77,5,235,6,89,8,49,9,249,9,152,8,5,7,66,6,244,7,4,12,199,15,222,17,155,18,1,17,245,14,116,12,151,9,155,7,99,5,208,4,227,
5,183,7,134,8,190,9,229,9,162,10,161,9,132,9,99,8,163,7,149,5,185,3,157,2,19,3,120,3,224,5,141,7,240,7,121,6,183,5,238,3,36,3,160,2,162,1,169,0,111,
0,60,0,180,1,157,2,237,2,96,1,233,255,185,254,204,254,166,255,254,255,93,0,32,0,118,0,26,1,123,0,204,255,3,254,121,251,121,249,103,247,115,247,182,247,61,249,231,249,186,
251,253,251,134,252,195,252,155,253,93,253,188,252,180,251,154,250,33,249,151,248,226,247,34,248,103,248,140,249,107,251,21,254,28,1,231,3,163,4,123,4,151,2,218,255,89,254,17,253,110,
253,22,254,173,254,227,254,156,255,163,1,170,2,125,1,13,0,61,254,2,254,106,254,89,255,106,255,97,254,11,254,111,253,128,254,29,255,190,255,134,255,247,255,8,1,75,3,199,3,27,
3,7,2,171,0,29,0,90,1,87,1,168,2,74,3,176,3,37,3,56,1,102,254,204,251,190,249,217,249,212,249,113,250,40,251,142,252,39,255,86,2,60,5,245,6,42,7,10,5,137,
3,218,2,254,2,52,3,33,3,196,2,36,2,88,1,43,1,47,2,231,4,33,7,25,9,160,9,6,10,88,9,58,8,29,7,199,6,150,5,112,4,55,2,118,1,251,255,68,0,45,
1,102,2,40,2,108,2,33,2,158,2,12,3,40,2,234,255,106,253,195,251,223,251,54,252,55,253,194,253,127,253,20,253,32,254,213,0,180,2,238,2,150,1,183,255,141,253,219,251,190,
250,120,249,142,250,246,252,12,255,49,1,5,1,14,255,60,252,207,250,117,249,225,249,128,249,36,249,45,249,228,248,61,250,109,253,103,1,69,4,1,5,23,4,160,1,248,254,151,254,17,
255,193,0,99,1,178,1,132,1,162,1,232,1,71,3,204,3,158,4,13,5,4,5,250,4,148,5,142,5,17,5,82,4,20,4,219,3,9,4,238,3,108,3,51,1,234,254,215,252,215,
250,144,250,6,251,96,252,226,253,106,255,117,0,252,0,175,0,61,2,64,3,236,4,224,4,114,3,10,1,142,254,24,253,166,252,18,252,97,251,218,250,240,250,104,251,162,251,16,253,62,
255,166,255,160,0,27,0,155,255,113,254,112,253,201,251,39,251,59,251,190,252,202,253,204,254,252,255,32,0,101,254,96,252,25,251,241,250,201,251,94,254,205,255,13,1,101,1,154,1,215,
0,80,255,249,253,115,252,235,251,227,252,35,254,1,255,97,255,234,255,88,0,5,1,177,0,240,0,207,0,51,0,15,0,210,254,2,254,117,254,138,255,237,1,168,3,188,4,120,3,106,
255,146,251,78,248,61,247,12,249,116,252,187,0,62,3,76,3,115,2,131,0,184,254,100,254,108,254,204,253,135,253,41,253,9,253,90,253,10,253,149,253,249,252,224,252,35,253,248,252,216,
254,58,1,136,3,129,4,107,3,249,0,235,253,250,251,213,251,25,251,17,251,150,250,50,251,154,251,68,252,209,252,53,253,95,254,190,255,139,0,74,1,183,1,16,2,208,1,174,0,142,
255,154,255,16,255,212,254,56,254,253,252,194,252,222,253,239,255,33,2,99,3,115,4,244,4,27,5,15,5,65,4,253,3,91,3,170,1,212,255,96,254,194,253,88,253,198,253,87,254,234,
254,10,0,88,1,132,2,17,3,209,1,80,255,247,252,183,251,44,252,33,253,146,254,225,255,133,255,80,254,167,251,170,249,248,247,106,247,199,248,24,251,139,252,171,252,87,253,157,252,84,
253,223,252,138,252,181,252,105,251,236,250,110,250,176,249,202,248,66,248,163,248,36,250,34,252,212,252,174,252,152,251,197,249,180,248,152,248,136,250,0,252,29,253,177,253,30,253,192,251,130,
250,209,249,26,249,68,249,218,250,69,253,75,255,17,0,7,0,160,255,51,255,73,255,95,255,127,255,13,255,126,254,18,254,128,253,19,253,60,253,143,252,254,251,219,250,39,250,130,249,251,
248,227,248,66,249,206,248,126,248,160,247,97,247,100,247,74,248,194,248,148,248,99,247,193,246,188,246,198,247,105,248,84,248,132,248,157,249,235,251,244,253,40,254,39,253,62,253,207,253,67,
255,46,1,57,2,2,4,198,4,97,5,241,5,78,6,121,7,26,8,217,7,121,7,150,5,69,4,72,2,115,0,108,255,174,254,148,255,33,1,4,3,121,4,245,4,1,5,236,3,223,
1,178,0,234,255,114,0,251,2,92,5,1,6,201,5,70,5,15,5,241,4,91,5,49,7,235,6,11,6,24,5,213,4,198,4,233,3,53,3,120,2,54,3,15,4,173,3,8,2,114,
0,239,255,109,0,29,1,104,1,38,2,186,2,225,3,185,4,183,4,197,3,151,3,14,3,117,2,209,1,252,1,184,1,176,0,1,1,3,2,230,2,113,3,219,2,77,2,230,0,14,
1,202,1,125,2,192,3,87,4,107,4,150,3,75,3,49,3,58,3,153,3,16,4,73,4,70,4,219,3,228,2,190,1,78,2,189,3,87,6,27,9,114,11,18,12,184,11,27,10,212,
8,199,6,49,5,126,3,32,3,50,2,113,1,244,0,94,0,165,255,204,255,61,255,142,255,139,1,21,4,1,7,11,9,95,9,148,8,236,5,26,3,7,2,64,1,95,1,69,1,168,
1,103,3,172,4,142,5,167,5,116,5,0,5,170,3,108,2,132,1,232,1,229,3,42,6,68,7,28,7,250,5,70,4,50,2,158,0,123,254,199,252,99,251,216,250,119,251,93,253,3,
0,100,2,176,2,173,2,20,2,125,1,224,0,234,255,234,253,23,252,230,250,55,251,90,252,228,253,216,254,53,255,12,0,207,1,226,2,230,3,109,4,249,4,86,5,139,5,30,4,178,
1,189,253,85,250,46,248,72,248,31,249,158,251,193,254,149,1,194,3,12,4,124,2,147,0,84,255,229,254,67,254,215,252,198,250,68,249,251,248,169,249,155,250,158,250,88,249,159,248,124,
249,200,250,70,253,149,0,59,3,35,5,15,5,127,3,154,0,210,253,25,252,105,252,62,253,66,254,221,254,176,253,58,253,161,252,4,253,158,253,2,255,79,0,88,1,3,2,243,1,53,
1,218,255,117,254,20,253,219,251,222,250,132,249,142,248,214,247,22,249,236,250,235,252,181,254,137,255,84,255,218,253,163,252,136,251,123,250,162,250,59,251,49,252,74,253,94,252,26,250,102,
247,221,244,129,244,67,246,159,248,71,251,155,253,38,0,243,1,124,2,115,1,136,255,243,253,170,252,34,251,36,250,209,248,17,248,145,248,226,251,27,0,173,4,198,6,227,7,248,7,68,
7,191,5,123,4,119,3,76,2,18,1,85,0,116,255,54,255,235,255,240,0,214,1,87,1,218,0,208,255,132,254,192,253,182,253,248,253,57,255,116,255,185,254,238,252,34,251,19,250,187,
249,23,251,110,253,115,0,151,3,59,6,237,6,225,5,193,4,203,3,121,3,208,2,102,2,163,1,118,1,189,1,23,2,122,2,119,2,193,2,60,3,196,4,140,6,40,8,162,7,132,
6,95,4,69,3,250,1,183,1,254,1,173,2,209,3,115,4,124,4,160,4,82,4,39,5,69,6,3,7,112,6,8,6,234,5,185,6,123,7,9,7,49,6,232,4,108,3,192,1,77,
0,8,0,64,0,161,1,22,4,175,6,198,9,213,11,129,12,211,11,28,10,242,8,171,7,113,6,204,5,186,5,75,6,56,7,78,8,188,8,198,8,235,7,156,7,215,6,36,6,116,
4,16,3,47,2,143,2,204,3,186,4,12,4,102,2,135,0,199,254,143,253,33,252,73,251,198,250,62,251,187,252,75,255,75,1,0,3,146,3,97,3,108,1,215,253,161,249,43,246,214,
243,189,243,77,245,150,247,110,249,100,251,103,253,184,254,103,254,225,252,207,250,247,248,128,247,118,246,141,245,32,245,165,245,106,246,7,247,18,247,127,246,146,245,122,245,212,245,215,246,224,
247,239,249,110,251,182,252,110,253,230,253,255,253,185,253,190,252,75,251,121,249,249,248,98,249,101,249,120,248,207,247,198,246,25,246,102,245,11,245,158,244,180,245,207,247,106,251,78,253,97,
254,151,253,100,252,77,250,243,247,19,246,200,244,252,244,149,247,51,250,72,252,227,252,168,252,187,251,173,250,40,250,121,249,146,248,215,247,118,248,103,249,200,249,186,249,20,250,204,250,123,
251,48,252,106,251,58,250,110,249,246,249,166,251,118,253,186,254,91,255,224,255,74,0,22,1,228,0,187,0,163,255,251,254,27,255,39,255,161,255,247,254,207,253,75,252,3,252,14,253,152,
255,148,1,70,3,3,3,11,2,151,0,39,0,204,254,120,255,205,0,168,2,192,3,198,5,157,6,154,6,58,6,154,5,122,4,75,3,27,3,142,3,74,5,70,7,41,9,133,9,157,
10,40,10,67,10,13,9,196,6,71,4,44,3,192,2,190,4,247,4,126,6,175,6,196,6,193,5,101,5,36,6,146,5,127,6,246,6,247,7,62,6,178,5,228,3,177,4,33,5,110,
6,226,7,231,9,108,10,125,11,192,11,50,12,248,9,112,8,70,6,207,5,145,6,95,7,88,7,177,7,84,7,58,6,43,5,227,5,159,4,69,4,218,4,123,6,195,7,172,10,58,
12,80,12,200,11,55,11,238,10,28,10,14,9,249,7,153,7,115,6,78,6,143,5,113,5,49,5,75,7,19,10,178,11,110,11,235,8,116,5,232,2,155,1,93,1,48,2,143,2,213,
4,222,5,64,6,79,5,50,2,223,254,227,252,38,253,14,255,22,1,159,2,212,3,204,4,96,5,58,5,80,3,62,1,223,254,186,252,86,252,78,252,184,253,26,255,94,1,196,2,129,
2,103,1,39,0,177,254,204,254,36,255,196,255,152,1,229,3,179,5,12,7,53,5,178,1,107,254,136,251,102,251,254,250,193,252,207,254,213,1,38,4,98,4,40,4,142,2,103,0,49,
254,130,252,200,251,42,252,207,252,106,254,235,255,73,1,2,2,157,3,131,3,77,3,100,2,208,1,122,1,153,2,18,2,66,1,70,1,187,0,8,1,141,2,252,1,112,0,12,255,186,
254,222,254,0,255,105,255,217,255,73,1,87,2,124,3,59,3,199,2,18,1,25,255,169,253,71,252,215,251,70,251,77,251,50,252,86,253,97,253,224,252,234,251,48,251,174,250,93,250,106,
251,211,251,99,253,137,254,33,254,48,253,107,251,206,249,166,248,196,248,224,250,1,253,97,255,216,0,35,2,246,1,72,0,212,253,78,251,87,249,37,249,11,250,33,251,36,251,139,251,104,
251,211,251,73,253,83,255,190,1,240,2,190,3,49,4,101,3,81,1,11,254,144,250,34,249,185,248,149,249,245,250,215,251,96,252,124,253,242,254,187,0,156,0,28,0,103,255,142,254,122,
253,122,252,34,251,231,249,124,249,34,250,168,250,77,251,10,252,248,252,179,254,13,0,221,0,171,0,106,255,31,254,134,253,183,253,39,253,212,252,248,252,220,252,74,253,189,252,110,251,9,
251,151,250,228,250,113,251,75,251,115,251,151,251,253,251,194,252,198,253,200,253,85,253,125,251,98,250,112,249,205,249,194,250,4,252,220,252,192,252,223,252,44,253,5,253,209,252,229,252,32,
253,244,253,54,255,93,255,57,255,189,254,198,254,165,254,12,255,202,254,137,254,248,254,20,255,124,255,209,255,192,255,115,0,102,1,86,2,159,2,187,1,29,0,84,255,92,255,21,0,12,
1,139,1,186,1,254,0,18,1,251,0,141,1,13,2,229,2,138,3,57,4,137,4,6,4,68,3,100,2,141,2,173,2,92,4,255,5,205,7,116,7,151,5,127,2,205,255,98,254,37,
254,248,253,70,254,71,254,231,254,221,255,54,1,92,1,235,1,12,1,97,0,135,254,227,252,231,251,27,252,205,252,190,253,180,253,202,253,5,253,113,251,83,251,22,251,162,251,156,252,129,
254,150,0,246,1,31,2,174,1,169,0,225,255,73,255,109,254,226,252,198,251,40,251,199,251,184,252,153,253,5,254,197,253,147,253,167,252,198,251,31,250,13,249,15,249,130,249,92,250,0,
251,135,250,132,249,8,248,90,247,186,246,190,245,203,244,68,244,204,244,148,246,5,249,93,251,78,253,255,253,142,253,36,252,213,250,252,248,226,247,197,247,69,248,16,249,6,249,189,247,46,
245,252,242,142,241,55,242,98,244,224,246,202,249,180,252,72,255,71,0,141,255,134,252,135,248,209,245,3,244,89,243,85,243,165,243,71,245,80,247,79,249,235,250,201,251,103,252,84,253,117,
253,181,253,96,253,210,252,123,252,168,252,63,253,250,253,19,254,160,252,109,251,117,250,163,250,7,251,120,251,117,252,64,253,169,253,87,253,132,252,64,252,156,251,143,251,254,251,142,252,34,
253,10,254,86,254,13,254,110,253,114,252,231,250,127,250,163,250,42,252,136,254,177,0,250,1,167,2,86,2,179,0,236,254,58,254,29,254,125,254,199,254,11,0,133,0,70,1,1,2,21,
3,226,3,187,3,10,3,180,1,223,0,114,1,245,2,55,5,128,6,131,5,116,3,162,1,235,255,32,255,65,254,159,253,90,253,133,253,66,254,25,254,196,253,230,253,221,254,204,0,243,
2,100,3,12,4,131,3,197,2,1,2,114,0,19,255,184,254,24,255,139,0,67,1,105,1,161,0,235,254,21,254,138,254,125,0,78,3,150,5,237,7,230,7,103,6,130,3,22,0,228,
252,230,250,83,251,193,253,253,0,250,3,103,6,125,7,215,7,67,7,167,5,100,3,35,1,144,255,201,255,53,1,38,3,168,4,250,4,226,3,184,2,69,2,47,2,120,2,5,3,1,
4,93,5,187,6,168,7,204,7,145,7,44,8,153,8,127,9,198,9,46,9,233,8,236,8,115,9,178,9,99,9,181,8,30,8,73,8,184,7,67,7,77,6,159,6,189,7,214,9,219,
11,103,12,121,11,33,10,51,8,201,7,148,7,107,8,81,9,59,9,12,9,156,7,198,5,177,3,214,1,216,2,119,4,122,7,89,9,240,10,134,11,240,11,206,11,44,11,235,10,52,
10,172,8,64,7,71,5,239,3,53,3,24,4,149,5,186,6,25,8,91,8,118,7,14,6,163,4,96,4,194,3,120,4,243,5,50,7,70,9,104,11,20,12,31,11,119,8,133,5,118,
3,219,1,203,1,145,2,220,2,29,4,145,4,134,5,212,5,175,3,116,2,12,3,118,3,52,4,101,4,145,4,200,4,24,6,244,5,216,5,249,5,7,6,88,5,84,5,142,4,5,
3,128,2,184,4,29,6,184,7,36,9,177,8,105,8,250,5,34,4,44,1,170,254,229,252,210,251,189,252,79,254,195,255,96,1,1,3,144,4,200,3,162,3,41,2,82,0,252,255,150,
255,71,0,218,0,35,255,185,253,118,250,27,248,125,245,236,245,110,247,77,250,244,252,233,254,69,255,168,255,207,254,83,253,31,251,41,249,98,248,226,247,236,246,187,246,238,246,100,249,210,
252,0,0,27,2,68,2,251,0,183,255,202,253,133,252,42,252,180,252,35,255,206,0,245,1,244,1,9,0,174,254,195,254,143,255,154,0,202,1,114,2,121,2,135,2,139,3,48,4,218,
4,146,4,138,3,235,1,156,0,245,255,215,255,76,0,87,1,43,2,139,2,194,2,125,3,106,4,53,5,243,6,18,8,111,8,139,7,160,5,111,3,248,0,128,254,73,253,59,253,143,
253,225,253,6,0,86,0,203,1,79,2,171,1,192,1,26,1,97,1,94,1,242,0,131,0,25,0,133,255,16,254,113,252,227,251,208,251,216,251,190,252,253,252,85,253,15,253,61,253,190,
252,42,252,54,251,237,250,246,250,144,250,205,250,15,250,130,249,234,248,15,248,61,248,244,247,236,248,60,251,230,252,161,254,32,255,160,254,27,254,93,253,27,253,82,252,94,251,156,250,11,
250,215,249,58,249,109,248,143,247,253,246,136,247,38,249,157,251,232,253,66,255,56,0,189,254,193,252,189,250,109,249,3,248,162,246,80,246,17,247,184,247,252,248,63,250,104,251,199,252,226,
253,97,254,141,253,95,251,50,248,214,245,37,245,213,245,74,247,213,248,177,250,203,251,5,252,248,251,160,250,86,249,241,247,158,247,9,248,56,249,29,249,165,248,200,247,142,247,96,248,188,
249,18,252,202,253,252,254,48,255,54,253,190,250,31,248,98,246,214,244,85,245,137,247,41,250,244,253,96,1,100,3,97,4,172,3,172,1,10,255,134,252,0,251,201,250,19,251,18,252,181,
253,177,254,94,0,210,1,32,3,83,4,53,4,205,3,234,1,198,255,245,252,30,251,5,250,88,250,57,252,132,254,139,0,120,1,139,0,158,254,19,252,139,249,211,247,135,246,91,247,189,
249,110,252,153,254,109,255,240,255,150,255,223,255,219,255,246,254,14,254,117,253,4,253,120,252,250,251,200,251,223,250,164,250,178,250,12,251,251,251,248,252,3,254,155,255,75,0,237,255,68,
254,209,252,205,250,102,249,10,250,175,250,77,251,43,252,66,253,92,254,162,254,84,255,85,255,217,254,42,254,14,254,201,253,249,253,146,254,165,255,113,0,46,1,93,2,70,3,196,3,117,
3,43,3,209,2,196,2,207,2,152,2,225,2,189,3,196,5,55,7,107,8,57,9,121,8,198,6,232,3,56,1,243,255,234,255,220,0,252,1,113,3,116,4,174,4,94,4,223,3,43,
2,168,1,81,0,118,0,136,1,78,3,132,5,224,6,183,7,37,8,120,7,44,7,203,5,229,4,117,3,128,2,77,2,136,2,132,2,126,2,194,2,142,3,139,4,67,5,235,4,204,
3,178,2,129,1,118,0,100,255,213,254,153,255,2,1,76,2,121,3,161,4,20,5,154,5,72,6,79,6,212,5,99,4,140,2,176,0,20,255,88,254,125,254,192,254,42,255,188,255,23,
1,129,2,54,4,205,4,12,5,115,5,130,6,128,7,119,8,165,7,56,6,157,3,12,2,27,2,248,2,0,4,187,3,47,4,103,4,55,4,29,4,67,3,91,2,76,1,17,0,137,
254,148,252,105,251,152,251,247,252,218,253,134,254,43,255,193,255,221,255,193,255,69,255,222,255,82,255,224,255,82,0,115,0,131,0,246,255,46,0,97,0,103,1,186,2,203,3,95,3,155,
2,75,1,168,0,103,255,200,254,242,254,166,255,78,0,6,1,12,1,211,0,136,0,166,255,151,254,209,253,191,253,61,254,12,254,49,255,173,255,156,0,79,1,48,2,235,2,2,3,146,
2,192,1,255,0,59,0,211,0,237,1,34,4,200,4,254,4,25,4,209,2,195,1,55,1,240,0,190,1,66,1,180,0,139,255,220,254,82,254,138,253,183,253,58,254,42,0,238,1,87,
2,34,2,211,1,10,1,39,0,3,255,245,254,32,255,228,255,227,1,197,2,227,2,154,1,154,255,255,254,64,254,177,254,233,255,141,0,154,0,99,0,47,255,17,254,226,253,169,254,233,
255,233,0,182,1,97,2,244,1,21,1,73,0,180,255,254,254,242,253,103,253,140,253,183,254,25,0,209,0,143,0,76,255,68,254,254,253,180,254,176,255,242,0,11,1,181,0,155,255,147,
254,222,252,97,251,219,249,16,250,16,251,14,252,184,251,185,250,85,249,34,248,247,247,65,249,114,251,223,252,160,254,41,255,39,254,62,252,27,250,136,248,71,248,179,248,123,249,72,250,232,
251,182,253,36,255,100,0,56,1,116,1,93,1,252,0,135,255,249,253,143,252,82,252,55,253,153,254,191,255,33,0,149,255,114,254,115,253,120,253,60,254,13,255,26,0,199,255,66,255,7,
0,13,1,236,1,44,2,20,2,21,2,77,2,40,2,25,2,22,2,104,2,3,3,190,3,25,4,248,3,163,2,36,1,174,255,191,255,6,1,70,2,178,3,108,4,8,5,71,4,98,
3,34,2,238,255,175,253,145,252,43,252,114,252,82,253,22,253,203,252,93,252,220,251,36,251,91,250,163,250,105,251,116,252,58,254,87,255,1,0,46,255,59,254,225,252,57,252,95,251,82,
251,23,251,60,252,196,252,193,253,215,254,154,255,189,0,20,1,24,1,99,0,60,255,200,253,139,252,61,252,222,251,81,251,242,250,119,251,211,252,202,254,28,0,156,0,251,255,115,255,35,
255,109,255,8,0,183,0,136,1,13,2,38,1,70,0,197,254,4,253,10,252,212,251,88,252,40,253,1,254,70,254,66,254,155,254,164,255,46,0,55,0,81,255,7,255,7,255,147,255,111,
255,134,255,31,0,206,0,116,1,92,1,35,0,25,255,235,254,59,0,167,1,28,3,222,3,93,3,62,2,110,0,206,253,1,252,84,251,228,252,170,255,153,2,218,4,111,5,91,4,85,
2,26,0,136,254,63,254,11,255,255,255,216,0,149,1,89,2,101,3,198,3,85,4,119,4,185,4,26,4,231,3,74,3,136,2,81,2,41,2,243,1,193,1,5,1,61,1,20,2,44,
4,69,6,1,7,113,6,185,4,107,2,178,0,223,255,168,255,247,255,1,1,185,1,103,1,170,0,106,255,96,254,19,254,94,254,40,255,238,255,65,0,67,0,86,0,88,255,19,254,29,
252,146,250,170,250,202,251,170,253,230,254,148,255,59,0,134,0,56,0,54,255,239,253,94,253,149,253,239,254,132,0,208,0,46,0,91,254,130,252,53,251,51,250,232,249,160,249,213,249,82,
250,2,251,243,251,133,253,62,255,78,0,255,0,43,1,195,0,179,254,82,252,203,250,78,250,208,250,191,251,178,252,79,253,245,253,32,255,27,0,1,1,185,1,27,2,190,2,209,2,51,
2,30,1,3,0,62,255,46,255,92,0,143,2,173,4,192,6,102,8,228,9,175,10,87,10,214,7,186,5,68,3,127,1,237,255,35,255,224,254,99,255,1,0,160,0,90,1,60,2,7,
3,27,4,165,5,12,7,235,7,136,8,90,9,66,10,98,10,23,10,90,9,83,8,125,7,78,7,150,7,252,7,9,8,24,8,66,8,175,8,82,9,47,10,216,10,248,10,60,11,115,
11,137,11,168,11,165,11,198,10,128,9,234,7,154,6,72,5,159,3,249,1,198,0,71,0,15,0,199,255,123,255,77,255,27,0,154,1,219,3,129,5,140,6,152,6,209,5,44,4,88,
1,185,254,222,252,100,252,108,253,11,255,233,0,126,2,12,3,23,3,151,2,131,1,66,0,122,255,13,255,199,254,71,254,22,254,216,253,55,254,203,255,197,1,2,3,143,2,22,1,77,
255,100,253,50,252,191,251,130,251,106,252,5,254,187,255,19,1,161,1,221,0,2,255,213,252,243,250,127,250,11,251,71,252,162,254,251,0,12,3,26,4,163,4,219,3,231,2,197,1,43,
1,203,0,160,0,141,0,25,1,15,2,174,3,102,4,223,3,56,2,67,0,233,254,133,254,227,254,25,0,1,2,236,3,156,5,131,6,66,6,104,4,207,1,153,255,61,254,155,253,67,
253,226,253,189,255,224,1,218,3,245,4,233,4,77,4,212,3,66,4,60,5,53,5,86,4,121,3,203,2,218,2,139,3,212,4,238,5,170,6,37,6,66,4,66,2,57,1,186,0,120,
1,70,2,72,3,127,3,189,3,117,3,136,2,85,1,1,0,242,254,211,254,213,254,237,254,216,254,176,254,205,254,221,254,52,254,185,253,148,253,176,253,28,254,239,253,162,253,97,253,25,
253,17,253,118,252,245,251,135,251,167,251,11,252,166,252,39,253,26,253,139,252,62,252,2,252,115,251,83,251,64,251,185,251,93,251,50,251,54,250,55,249,237,248,133,249,233,250,157,251,129,
252,51,252,211,251,170,250,170,248,123,247,255,245,21,246,109,246,202,247,228,248,115,249,219,249,212,249,109,248,223,246,248,244,101,243,135,243,105,244,22,246,201,247,6,249,120,249,62,249,139,
249,113,249,116,249,237,248,35,249,224,248,172,248,1,248,16,247,152,246,43,246,0,247,208,247,220,249,236,251,176,253,44,255,181,255,58,255,19,254,72,253,147,251,224,251,43,252,108,253,250,
253,71,254,52,254,69,253,246,252,115,251,247,250,151,251,59,253,195,255,152,1,123,2,213,1,107,0,79,254,182,252,21,250,149,249,19,249,83,249,103,250,66,252,200,253,225,254,140,254,202,
254,210,254,231,253,35,253,242,252,247,252,29,253,52,255,1,2,242,3,153,4,62,4,155,2,247,0,121,254,138,252,124,250,127,249,40,249,97,251,40,254,88,2,105,6,196,9,77,11,77,
11,3,10,155,7,86,5,222,3,221,2,225,2,48,4,38,5,94,6,232,6,55,7,87,6,153,5,120,3,241,1,227,0,116,1,117,3,98,6,83,8,196,9,148,10,54,10,80,8,175,
5,40,3,176,0,180,255,55,0,141,0,164,0,253,0,34,1,106,2,79,3,248,3,237,3,184,3,163,3,169,3,98,3,245,2,205,1,89,1,0,1,173,2,35,4,156,4,122,4,30,
5,31,5,234,4,104,4,148,4,70,4,235,4,65,5,159,6,121,7,160,8,194,9,28,10,145,10,35,10,165,9,152,8,78,7,32,6,227,4,172,3,42,3,76,3,190,3,97,5,136,
6,78,6,244,4,167,2,156,0,193,255,62,0,49,1,44,3,245,4,29,6,252,5,89,4,38,1,63,255,194,253,230,253,127,255,112,1,168,3,57,5,37,6,67,5,13,4,214,1,79,
255,39,254,215,253,143,255,143,1,213,3,59,5,19,7,218,8,223,9,198,9,208,7,92,5,186,2,223,0,193,255,98,255,196,255,191,0,25,1,150,0,96,0,65,255,25,254,196,253,48,
254,153,255,244,0,196,1,177,0,187,254,110,252,233,249,246,248,82,249,245,250,135,253,108,255,187,0,207,0,163,255,88,254,233,252,189,251,162,251,89,251,14,252,121,252,239,252,138,253,9,
254,219,253,225,252,47,252,20,252,78,252,27,253,3,254,107,254,30,254,151,253,242,251,175,250,120,249,179,248,42,249,111,250,186,251,170,252,170,252,228,251,145,251,81,251,252,251,209,252,196,
253,153,254,222,254,44,255,172,254,234,253,174,252,221,251,116,251,191,251,81,252,128,252,51,252,212,251,20,252,185,251,184,251,76,252,40,253,60,254,150,255,95,0,199,0,217,0,179,255,51,
255,128,253,218,251,35,250,156,249,154,249,167,250,253,251,90,253,148,254,81,255,211,255,174,255,242,254,221,253,127,252,35,251,141,250,42,251,64,252,173,254,105,0,48,2,192,1,21,0,123,
253,125,249,223,246,45,245,86,245,219,246,199,248,232,250,177,252,111,253,96,253,210,252,163,252,4,252,214,250,138,250,191,249,138,249,77,249,159,248,92,248,237,246,61,246,96,246,139,247,83,
249,108,251,45,253,68,254,189,253,238,251,71,250,116,248,130,247,118,247,186,247,126,248,95,249,185,250,254,250,9,251,3,251,50,251,18,250,3,249,125,247,23,246,115,245,46,246,9,248,88,
250,104,252,22,254,50,255,107,0,136,0,253,255,197,254,234,252,164,250,103,248,245,246,252,246,56,248,209,250,13,254,3,1,192,3,30,5,156,5,114,4,49,2,1,0,149,253,66,251,107,
249,130,248,169,248,36,250,236,252,91,0,167,2,203,3,77,3,144,1,192,255,217,253,14,253,192,252,105,252,113,252,186,252,231,252,27,253,73,253,184,253,68,254,193,254,229,254,26,255,114,
255,46,0,132,1,57,2,247,1,249,0,252,255,137,254,160,253,132,253,185,254,227,0,49,3,249,4,192,5,123,4,223,1,35,0,47,255,233,254,208,254,58,255,152,255,151,255,216,255,144,
255,214,254,116,254,251,253,156,253,112,253,195,253,71,255,24,1,23,2,133,2,44,1,103,255,41,253,69,251,107,250,198,250,112,252,81,254,102,0,222,1,181,2,163,2,35,2,244,1,73,
1,112,0,168,255,206,255,101,0,221,1,189,3,14,6,220,7,226,8,241,8,250,7,200,6,233,5,157,5,39,6,39,7,150,7,34,8,124,8,70,8,163,7,121,7,125,7,29,8,27,
9,191,9,17,9,58,7,38,5,105,3,94,2,196,1,204,1,32,3,226,4,203,6,67,8,40,9,89,9,90,8,221,6,57,5,154,3,188,2,159,2,102,3,161,4,219,5,10,7,180,
7,195,7,157,7,151,7,93,7,248,6,43,6,245,4,213,3,14,3,236,2,43,3,35,4,197,4,90,5,155,5,222,5,60,5,86,4,89,3,115,2,157,1,65,1,61,1,239,1,210,
2,9,4,50,4,248,3,147,2,126,1,156,0,89,0,54,0,164,0,245,0,147,1,38,2,186,2,248,2,39,2,132,0,217,254,195,253,111,253,63,254,54,255,69,0,127,1,205,2,144,
3,67,3,55,2,104,1,132,0,66,255,37,253,229,251,201,251,81,253,132,255,82,1,53,2,134,2,186,2,255,2,36,3,81,3,196,2,68,1,142,0,166,255,237,254,241,254,202,254,86,
255,151,255,12,0,203,255,181,0,124,1,158,2,53,3,74,3,170,3,79,4,41,4,24,3,79,2,215,0,124,255,165,253,18,253,223,251,25,252,117,252,245,253,16,255,37,0,170,0,57,
1,70,1,130,1,21,0,220,253,84,251,89,250,9,251,122,252,89,254,226,255,99,1,83,2,247,2,103,2,73,1,107,255,250,254,237,254,182,0,202,2,30,4,149,6,190,7,96,8,212,
6,201,4,252,1,8,0,128,254,102,254,97,255,88,255,160,0,197,0,56,1,210,1,141,1,65,1,102,1,139,1,145,1,236,1,135,1,222,0,41,0,211,255,84,255,145,255,132,0,189,
1,140,2,177,2,232,2,9,3,163,2,187,3,29,4,193,4,23,5,90,5,237,5,168,5,54,5,1,5,73,5,97,5,103,5,214,4,126,5,248,5,27,6,107,5,46,4,203,2,189,
2,171,2,86,4,206,5,222,7,1,9,144,8,228,7,59,7,11,6,94,5,167,5,9,5,58,5,204,4,82,5,16,6,148,6,233,6,12,7,116,6,204,5,223,4,232,3,175,3,254,
2,207,2,34,2,134,2,228,2,72,3,48,3,36,3,10,2,242,1,44,2,7,3,34,3,185,3,219,3,33,4,157,3,210,3,134,3,16,2,41,1,30,0,171,255,199,255,253,255,86,
1,34,3,241,3,223,3,37,2,156,0,36,255,141,253,162,252,126,251,215,250,47,251,127,252,241,253,156,255,165,0,3,1,157,0,251,255,78,255,79,255,206,254,227,254,70,254,134,253,25,
253,176,253,236,254,79,255,169,255,150,255,208,255,38,0,129,255,76,255,147,255,91,255,191,254,61,253,103,252,104,252,58,253,97,254,16,0,100,1,134,1,76,1,226,255,88,255,95,254,229,
253,207,252,252,251,16,252,187,252,244,253,173,254,128,255,154,255,60,255,109,254,168,253,80,252,68,251,71,251,109,252,129,253,15,254,145,254,86,254,237,253,29,253,11,252,148,251,43,251,156,
251,58,252,60,252,168,252,33,252,49,252,177,251,203,251,157,251,140,251,205,250,101,250,140,250,37,251,61,251,148,250,164,250,137,250,13,250,195,249,130,249,133,249,104,249,158,249,183,249,242,
250,223,250,201,250,175,249,67,248,68,248,111,248,85,249,211,249,22,251,18,252,115,252,87,252,156,250,15,249,232,247,127,246,161,244,232,243,102,244,115,246,147,249,237,251,32,253,65,253,208,
252,38,251,204,249,43,248,57,247,93,246,89,246,189,246,120,247,48,248,243,248,98,249,197,249,98,250,231,250,61,251,136,251,169,251,63,252,217,252,101,253,14,253,23,252,184,250,140,249,102,
248,126,247,60,247,6,247,188,247,94,248,209,249,51,251,141,252,237,252,251,251,209,249,91,247,200,245,70,245,167,245,197,246,62,248,94,249,91,250,243,249,85,249,84,249,192,249,39,250,242,
249,38,250,145,250,234,250,186,251,196,251,17,252,232,251,109,251,97,251,120,251,14,252,179,252,25,252,125,251,81,251,152,251,17,252,125,251,118,251,239,250,201,250,27,251,241,250,199,250,231,
250,30,251,137,251,222,250,97,250,246,249,128,249,173,249,62,250,213,250,251,251,38,252,52,252,5,252,119,251,25,251,102,250,230,249,114,249,13,250,228,250,95,252,113,253,16,254,248,253,46,
253,10,252,244,250,185,250,145,250,136,251,63,253,38,255,61,1,227,2,242,3,145,4,211,4,99,4,83,3,58,1,49,255,247,253,65,253,171,253,54,255,28,2,81,5,39,8,200,9,72,
9,146,7,239,4,27,3,99,1,50,1,175,1,188,2,39,4,53,5,58,5,182,4,238,3,46,3,55,3,45,3,57,4,28,5,51,6,111,6,115,6,18,6,253,5,74,6,174,5,216,
5,98,6,2,7,46,7,165,7,122,7,202,6,144,6,194,6,176,6,223,6,112,7,113,8,62,9,81,10,246,10,22,11,173,10,238,9,209,8,122,7,76,6,161,5,215,4,68,5,195,
6,54,8,46,9,12,9,87,7,247,4,173,2,6,0,131,254,19,254,240,254,25,1,248,3,180,5,247,6,135,6,29,6,18,5,63,4,133,3,218,2,187,2,71,2,44,3,52,3,139,
2,36,1,6,0,134,255,94,255,71,0,102,2,88,4,247,5,128,7,171,6,119,4,142,1,44,255,107,253,131,253,138,254,205,255,141,1,94,2,170,3,134,3,209,2,203,2,42,2,228,
1,12,2,20,3,53,4,165,5,3,7,79,7,208,6,68,5,90,4,146,2,89,1,82,1,35,2,65,4,23,6,180,7,100,8,75,7,219,5,161,4,45,3,0,2,190,1,17,2,186,
2,121,3,214,3,158,3,213,2,82,2,214,1,12,2,155,2,37,4,16,6,8,8,229,8,18,9,169,7,243,5,86,4,36,3,107,2,91,1,44,1,38,2,25,3,4,4,32,5,20,
6,193,6,47,7,52,7,229,6,37,5,180,3,31,2,70,0,3,255,220,254,236,255,145,0,245,1,136,2,44,3,4,3,73,2,170,1,106,1,224,0,233,0,35,1,4,0,28,255,106,
254,25,254,113,254,68,254,11,254,62,253,72,251,54,250,128,249,198,249,150,249,252,249,76,251,149,252,53,253,52,253,152,252,228,251,58,250,100,249,73,249,106,249,51,251,252,252,197,255,1,
0,70,255,49,254,186,252,26,252,211,251,65,252,141,252,16,253,246,253,31,255,38,255,7,255,158,254,169,254,209,255,243,0,65,2,153,3,161,3,217,2,157,1,35,0,107,255,181,255,97,
0,37,1,15,2,202,2,4,3,189,2,22,2,220,1,1,2,130,1,181,255,168,254,19,254,44,254,20,255,84,0,72,1,126,2,18,3,241,2,66,2,239,0,17,0,7,0,126,0,251,
0,41,1,173,1,24,2,18,2,247,1,206,1,168,1,106,1,135,1,230,1,165,2,91,3,199,4,82,5,189,4,107,3,21,2,185,0,243,255,121,0,180,1,128,3,45,5,172,6,82,
7,12,7,247,4,153,2,246,255,195,253,123,252,97,251,64,251,109,252,6,254,94,255,225,0,242,1,103,2,49,2,243,0,82,255,191,252,82,250,148,248,241,247,223,248,214,250,212,252,43,
254,96,254,136,253,226,251,112,250,113,250,149,251,155,253,203,255,20,1,116,1,247,0,196,255,240,253,201,252,42,252,73,252,221,252,211,253,227,254,88,255,229,255,75,0,183,0,114,0,193,
255,7,255,179,253,35,253,200,252,25,253,69,254,27,0,6,2,171,3,238,4,231,4,136,3,155,1,146,255,89,254,133,254,137,255,170,0,138,1,247,1,37,2,21,2,236,1,66,1,10,
0,124,254,58,253,111,252,76,252,236,252,24,254,152,255,67,0,155,0,74,0,219,255,51,255,131,254,220,253,106,253,61,253,33,252,160,251,96,251,67,252,219,252,157,253,150,253,164,253,139,
253,1,253,92,252,139,251,186,250,26,250,44,250,202,250,253,250,35,251,147,251,226,251,19,252,112,252,161,252,92,252,97,252,167,252,205,252,88,253,146,253,241,252,46,252,242,250,52,250,138,
249,202,249,97,250,119,251,115,252,51,253,37,253,114,252,236,251,108,251,52,251,247,251,223,252,128,253,109,254,82,255,88,255,55,254,192,252,43,251,235,249,195,249,133,250,56,252,113,254,218,
0,72,2,27,2,189,0,75,255,148,253,26,252,163,251,47,252,59,253,243,254,216,0,105,2,86,3,5,3,206,1,73,0,173,254,66,254,227,254,218,255,85,0,33,0,119,255,244,254,171,
254,133,254,162,254,75,254,27,254,65,254,3,255,1,0,227,0,39,1,147,1,173,1,227,1,16,2,51,2,10,2,204,1,136,1,68,1,187,0,51,0,45,0,111,0,76,1,240,1,120,
2,177,1,49,0,72,255,213,253,245,252,22,253,219,253,189,254,170,255,228,255,53,255,225,253,112,252,183,251,99,251,179,251,97,252,215,252,173,253,11,255,153,255,177,255,229,254,38,253,78,
252,175,251,26,252,29,252,175,252,152,253,224,253,194,254,30,255,1,255,167,253,94,252,94,251,15,251,129,250,42,250,28,250,218,249,174,249,137,249,234,248,71,248,13,249,89,250,134,251,104,
253,154,254,168,255,128,255,222,254,242,253,128,252,56,251,225,250,181,250,241,250,202,251,212,252,76,254,148,255,138,0,44,1,86,1,186,1,118,1,66,1,197,0,92,0,86,0,86,0,125,
0,173,0,61,0,194,255,121,255,54,255,89,255,53,0,101,1,122,2,181,3,191,4,205,4,79,4,94,3,192,1,50,0,181,255,164,255,174,0,211,2,200,4,19,6,163,6,75,6,146,
5,165,4,128,4,0,4,93,3,54,3,59,3,254,2,95,2,196,1,52,1,41,1,217,1,97,2,122,2,73,2,126,2,112,2,43,2,95,2,25,3,22,4,132,5,84,6,194,6,30,
6,215,5,59,6,240,6,175,7,214,8,108,8,220,7,16,6,19,4,46,3,100,3,52,4,46,5,145,5,212,5,208,5,81,6,199,5,106,5,124,4,191,3,40,3,105,2,103,2,191,
2,153,3,130,4,91,4,110,4,199,3,244,3,150,4,38,5,80,7,225,8,51,10,194,10,33,10,230,8,189,6,108,4,122,3,49,3,4,4,128,5,180,7,4,9,86,9,21,8,75,
6,146,4,239,3,250,3,246,4,236,5,139,6,205,6,127,7,222,7,44,8,254,7,47,8,82,8,149,8,103,8,204,8,110,8,25,8,197,7,138,7,114,7,51,7,46,7,205,6,22,
6,141,5,79,4,59,4,38,4,122,4,74,4,134,3,226,2,123,2,84,2,29,3,51,3,230,3,57,3,193,2,50,2,95,1,71,1,206,1,78,2,219,2,42,3,219,2,34,2,90,
1,75,1,53,1,9,1,79,0,61,0,29,0,234,255,139,255,128,255,82,255,131,255,60,0,176,255,72,255,38,255,226,254,46,255,46,255,133,255,87,255,36,0,59,0,36,0,84,255,200,
253,20,252,97,251,17,251,204,251,134,252,30,253,200,253,184,253,221,253,146,253,19,253,217,252,112,252,236,251,230,250,129,251,183,251,206,252,78,253,247,253,184,253,202,253,75,253,64,252,218,
250,171,250,162,250,55,251,2,252,71,253,139,254,14,255,63,255,243,254,12,255,59,254,215,253,203,253,119,253,251,253,179,254,59,255,76,255,62,254,66,253,42,252,19,251,117,250,248,250,24,
252,130,253,208,253,137,253,92,252,207,250,14,250,221,249,213,249,82,250,98,251,223,251,42,253,129,253,200,252,176,251,92,251,111,250,19,251,143,251,170,251,53,251,124,251,30,250,161,249,61,
249,93,249,243,249,50,251,40,253,255,254,11,0,123,0,41,0,100,255,232,254,31,254,78,254,151,254,102,255,85,255,113,254,250,252,16,251,17,250,66,249,176,248,185,248,45,249,113,250,234,
250,68,252,137,252,242,253,4,255,131,255,229,254,99,254,32,254,175,254,96,255,82,255,113,255,39,254,137,253,142,252,215,252,116,253,155,253,110,254,238,254,79,255,198,255,127,255,252,254,153,
253,239,252,72,252,46,252,213,252,90,253,42,254,215,254,85,255,137,255,50,0,208,0,42,1,159,1,141,2,64,3,35,4,113,4,152,4,88,3,120,2,75,1,93,0,25,0,183,0,32,
1,150,1,108,1,16,1,52,0,38,0,195,255,174,255,217,255,71,0,253,255,233,255,6,0,206,255,118,0,141,0,92,0,108,255,52,254,42,253,220,252,95,253,153,253,54,254,159,254,201,
254,201,254,111,254,127,254,94,254,72,254,202,253,241,253,61,253,205,252,0,253,114,253,127,253,224,252,241,252,210,252,82,253,99,253,92,254,28,254,45,254,159,253,200,252,183,251,153,250,101,
249,242,248,57,248,31,248,71,248,14,249,134,250,239,252,83,254,9,255,102,254,220,252,150,251,113,250,112,250,5,250,122,250,154,250,173,251,141,252,119,253,11,254,124,254,230,254,8,254,125,
253,105,252,246,250,250,249,240,248,92,249,143,249,131,250,185,251,182,252,189,253,0,254,115,254,245,253,138,253,206,252,57,253,159,253,244,254,50,0,59,1,239,1,197,1,63,1,71,1,51,
1,151,1,95,2,79,2,235,1,51,1,187,0,230,0,244,0,92,0,43,0,232,255,140,255,135,255,150,255,93,255,128,255,76,0,72,1,205,2,111,4,92,5,138,5,123,4,84,3,109,
1,244,255,177,254,253,253,46,254,177,254,64,255,111,0,142,0,2,1,183,0,74,1,134,2,254,2,91,3,147,3,153,2,205,1,132,0,170,255,145,254,98,254,158,253,35,253,25,253,83,
253,7,253,20,253,246,252,165,253,108,254,47,254,141,254,116,254,34,254,101,253,70,252,193,251,82,251,229,250,171,251,197,252,217,253,184,254,248,255,228,0,123,1,74,2,75,2,84,2,204,
1,174,0,236,255,56,255,27,255,187,254,204,254,114,254,224,254,195,255,159,0,19,2,200,2,207,2,111,2,80,1,18,0,74,255,127,255,166,255,90,0,116,0,236,0,47,1,115,1,25,
2,248,2,188,3,75,4,156,4,93,4,26,4,53,4,95,4,109,4,6,4,123,3,186,2,28,2,74,1,222,0,32,1,46,1,246,1,102,2,66,3,167,3,47,4,203,3,3,3,136,
1,165,0,131,0,162,0,84,1,118,2,29,3,43,4,15,5,159,5,35,6,6,6,89,5,78,4,40,3,128,2,222,1,48,2,217,1,16,2,250,1,232,1,174,2,90,3,185,4,178,
5,185,6,216,6,143,6,76,6,155,5,164,4,241,3,4,3,187,2,151,2,230,2,243,3,72,5,243,6,204,7,203,7,169,7,73,7,198,6,34,6,102,5,185,4,138,4,77,4,213,
3,138,3,62,3,6,3,40,3,70,3,120,3,200,3,17,4,112,4,121,4,97,4,191,3,252,2,114,2,84,2,109,2,42,3,116,3,86,3,207,2,192,1,24,1,185,0,249,0,195,
1,3,3,129,4,214,4,44,4,145,2,57,0,75,254,13,253,218,252,251,253,218,255,148,1,218,2,115,3,102,3,139,2,156,1,145,0,64,0,78,0,160,0,45,1,76,1,163,0,36,
0,94,255,151,254,159,253,83,253,203,253,223,253,115,254,183,255,253,0,241,1,0,2,15,1,42,255,239,252,166,251,125,250,246,250,35,252,57,253,209,254,188,255,242,255,199,255,101,255,150,
254,99,254,105,254,192,254,103,255,113,0,99,1,163,1,224,0,50,255,123,253,248,251,29,251,216,250,99,251,50,252,243,252,4,254,133,254,228,254,96,254,233,253,103,253,123,252,215,251,140,
251,216,251,158,252,197,253,141,254,59,255,56,255,203,254,209,253,208,252,213,251,129,251,127,251,66,252,76,253,227,254,53,0,92,1,32,2,161,2,96,2,191,1,77,1,165,0,249,255,253,
255,137,0,102,1,69,2,189,2,248,2,167,2,4,2,45,1,35,0,192,255,154,255,139,255,152,255,69,255,205,254,135,254,38,254,222,253,1,254,44,254,74,254,93,254,113,254,184,254,224,
254,157,255,36,0,75,0,88,0,128,0,242,0,60,1,54,1,239,0,115,0,170,255,245,254,161,254,43,255,16,0,7,1,144,1,139,1,116,1,49,1,137,0,119,255,58,254,31,253,234,
252,224,252,134,253,82,254,78,255,1,0,100,0,172,0,219,0,3,1,66,1,230,1,93,2,153,2,190,2,234,2,40,3,27,3,238,2,199,2,152,2,146,2,186,2,77,3,151,3,228,
3,63,4,156,4,234,4,15,5,251,4,109,4,148,3,197,2,255,1,212,1,198,1,147,2,161,3,209,4,243,5,114,6,162,6,136,5,151,3,175,1,148,0,124,255,222,255,175,0,64,
2,41,4,38,5,245,5,236,5,45,5,110,4,38,3,212,2,85,2,178,1,94,2,20,3,144,3,253,3,138,4,118,4,222,4,57,5,41,5,104,5,159,5,203,5,44,6,171,6,76,
6,23,6,45,5,66,4,163,3,167,3,125,3,59,4,15,5,180,5,171,5,16,5,152,4,18,4,101,3,158,3,41,3,180,3,198,3,159,2,116,2,93,1,150,0,184,0,158,0,24,
2,228,3,119,4,183,4,109,4,119,3,205,1,50,1,210,0,5,1,213,1,52,2,28,2,4,2,253,1,186,1,204,1,131,1,77,1,211,255,245,254,130,254,246,253,93,254,145,254,116,
255,77,0,132,0,148,0,221,0,32,1,7,1,73,1,111,0,16,255,233,253,210,252,227,251,47,252,155,252,146,252,225,251,100,251,98,251,180,251,204,252,208,253,168,254,178,255,230,255,86,
0,253,255,62,254,247,252,160,250,162,249,119,248,144,248,181,249,54,250,30,251,188,251,114,252,76,253,186,253,98,253,112,253,181,253,42,253,129,253,183,252,7,252,19,251,233,250,197,250,32,
250,150,249,140,249,226,249,119,250,24,250,121,250,231,250,244,250,101,251,75,251,231,250,6,251,156,250,68,250,18,250,208,249,104,250,42,250,164,249,60,249,253,248,229,248,108,248,155,247,60,
247,4,247,133,246,143,246,201,246,160,247,154,247,176,247,107,247,134,246,79,246,246,245,29,247,213,248,140,250,177,251,61,252,78,252,2,252,103,251,145,251,153,251,95,251,193,251,182,251,231,
251,50,251,89,251,88,251,44,251,230,251,57,252,137,252,90,253,51,254,35,255,108,255,72,0,40,0,252,255,93,255,95,254,106,253,18,253,178,252,214,253,191,254,63,0,215,0,8,2,216,
2,137,2,136,1,147,0,11,255,138,253,16,252,42,251,87,250,216,249,24,250,225,250,15,251,148,251,132,252,170,252,126,252,7,252,228,252,219,253,221,253,59,254,159,254,237,254,103,255,30,
255,67,254,125,253,203,252,77,253,186,253,132,254,71,255,224,255,175,0,225,1,204,2,149,3,34,3,186,1,9,0,251,253,10,253,179,252,81,253,71,254,171,255,83,0,13,1,244,0,204,
0,108,0,208,255,221,255,198,255,212,255,63,0,244,0,188,1,23,2,72,2,124,2,58,2,245,1,10,1,212,255,244,254,65,254,255,253,83,254,34,255,98,0,166,1,133,1,53,1,131,
0,214,255,115,255,38,255,185,254,134,254,28,255,240,255,201,0,155,1,99,1,146,0,79,255,40,254,141,253,150,253,56,254,91,255,145,0,132,1,26,2,204,1,231,0,207,255,242,254,12,
254,196,253,122,253,133,253,179,253,208,253,194,254,71,0,155,1,158,2,216,2,183,2,40,2,59,1,108,0,31,0,19,0,96,0,130,0,10,0,103,255,45,255,235,254,66,255,122,255,107,
0,195,0,71,1,194,2,253,3,122,4,67,4,125,2,90,0,184,254,93,254,212,253,170,253,86,253,118,253,196,253,149,254,51,254,0,254,124,254,155,254,209,255,236,0,26,2,104,3,34,
4,217,4,169,4,51,4,28,4,19,4,31,4,133,4,206,3,201,2,112,1,18,0,206,255,235,255,77,0,2,1,59,1,168,1,98,2,88,3,146,4,134,5,137,6,71,6,16,5,63,
3,177,1,88,0,76,0,105,0,232,1,236,3,161,5,80,7,33,8,182,7,75,7,149,6,251,5,199,5,174,5,146,5,198,5,249,5,73,6,15,6,82,5,61,4,6,3,12,2,197,
1,176,1,195,1,128,2,11,3,135,3,236,3,242,3,192,3,58,3,22,2,41,1,153,0,146,0,202,0,110,1,227,1,30,2,86,2,184,2,105,2,183,1,72,0,158,254,4,253,194,
251,159,251,229,252,40,255,144,1,206,3,59,4,227,3,152,2,130,0,102,254,170,252,165,251,126,251,91,252,22,254,49,255,87,0,48,1,88,1,14,1,150,0,229,0,174,1,140,2,3,
3,2,3,187,2,182,1,125,0,42,255,161,254,57,254,158,254,118,255,115,0,51,1,213,0,110,0,168,255,147,255,234,255,22,0,38,0,149,0,197,0,11,1,216,0,124,0,108,255,215,
253,71,252,27,251,6,251,120,251,66,252,92,253,120,254,236,254,42,255,186,254,250,253,114,253,252,252,57,253,228,253,91,254,242,254,32,255,40,255,125,254,168,253,176,252,188,251,67,251,86,
251,215,251,195,252,127,253,89,254,164,254,119,254,3,254,183,253,122,253,97,253,233,253,51,254,145,254,156,254,201,253,215,252,81,252,252,251,181,252,105,253,102,254,140,255,239,255,249,255,235,
255,231,255,109,255,154,254,51,254,167,253,33,253,190,252,190,252,41,253,212,253,216,254,63,0,85,1,33,2,69,2,92,1,134,0,250,255,231,255,21,0,107,0,106,0,69,0,13,0,192,
255,178,255,234,255,64,0,153,0,156,1,26,2,155,2,198,2,231,2,52,3,147,3,166,3,157,3,103,3,34,3,146,2,253,1,162,1,253,1,85,2,180,2,133,2,164,2,135,2,85,
2,228,1,29,1,252,0,63,0,211,255,217,255,224,0,145,2,231,3,49,5,169,5,184,4,248,2,204,0,240,254,10,254,74,254,129,255,93,0,210,0,72,1,92,1,52,1,11,1,237,
0,133,0,103,0,183,0,71,1,116,1,113,1,71,1,212,0,130,0,60,0,59,0,114,0,240,0,167,1,84,2,89,2,216,1,195,0,107,255,54,254,132,253,178,253,158,254,240,255,242,
1,238,3,142,4,45,4,92,2,183,255,85,253,201,251,64,251,88,251,164,252,96,254,250,255,48,1,119,1,216,0,179,255,178,254,192,253,7,253,252,252,156,253,23,254,101,254,168,254,246,
254,95,255,203,255,97,0,200,0,224,0,25,1,191,0,217,255,47,255,186,254,118,254,31,254,254,253,41,254,75,254,227,254,126,255,202,255,20,0,230,255,206,255,101,255,219,254,75,254,58,
254,96,254,220,254,204,255,185,0,225,0,123,0,182,255,200,254,245,253,174,253,10,254,180,254,93,255,83,0,60,1,198,1,58,2,231,2,40,3,16,3,170,2,195,1,211,0,197,255,204,
254,65,254,249,253,236,253,72,254,249,254,179,255,154,0,238,0,11,1,156,0,40,0,36,0,93,0,24,1,238,1,255,2,174,3,112,3,179,2,14,2,135,1,56,1,77,1,123,1,143,
1,218,1,111,2,50,3,150,3,58,3,132,2,193,1,210,0,31,0,12,0,156,0,155,1,128,2,14,3,254,2,112,2,216,1,117,1,118,1,152,1,252,1,40,2,19,2,255,1,212,
1,138,1,107,1,103,1,31,1,176,0,48,0,217,255,213,255,74,255,245,254,186,254,181,254,28,255,122,255,92,0,21,1,166,1,122,1,219,0,147,255,127,254,68,253,132,252,168,252,133,
253,226,254,9,0,236,0,96,1,98,1,109,1,171,1,28,2,166,2,255,2,224,2,255,1,10,1,54,0,109,255,90,255,15,0,63,1,211,2,109,4,214,5,53,6,1,6,56,5,90,
4,23,3,84,2,7,2,159,1,88,1,14,1,234,0,43,1,237,1,17,3,57,4,216,4,6,5,148,4,170,3,154,2,198,1,55,1,72,1,76,2,172,3,185,5,39,7,239,7,33,
8,25,7,92,5,147,3,147,2,78,2,130,2,30,3,193,3,43,4,136,4,148,4,134,4,4,4,138,3,33,3,252,2,86,3,31,4,219,4,69,5,43,5,222,4,16,4,229,2,93,
2,13,2,183,1,174,1,239,1,52,2,50,2,108,2,234,2,92,3,53,3,213,2,57,2,115,1,170,0,118,0,122,0,107,0,36,0,199,255,96,255,195,254,19,254,122,253,94,253,158,
253,247,253,136,254,176,254,76,254,190,253,36,253,2,253,96,253,114,254,91,255,233,255,34,0,239,255,99,255,175,254,87,254,107,254,134,254,179,254,219,254,220,254,127,254,4,254,26,254,56,
254,140,254,179,254,22,254,58,253,55,252,124,251,54,251,241,250,180,250,122,250,136,250,33,251,188,251,63,252,102,252,103,252,70,252,204,251,180,250,252,249,186,249,245,249,124,250,51,251,10,
252,133,252,162,252,119,252,68,252,70,252,16,252,139,251,215,250,18,250,98,249,59,249,230,249,20,251,70,252,40,253,209,253,9,254,151,253,196,252,216,251,85,251,59,251,140,251,246,251,51,
252,169,252,193,252,146,252,51,252,240,251,230,251,51,252,247,252,55,254,64,255,203,255,207,255,91,255,148,254,188,253,100,253,182,253,59,254,175,254,250,254,59,255,73,255,11,255,159,254,251,
253,125,253,74,253,92,253,49,253,215,252,169,252,153,252,40,253,186,253,189,254,96,255,108,255,44,255,187,254,46,254,218,253,201,253,233,253,41,254,179,254,82,255,247,255,98,0,151,0,218,
0,203,0,214,0,150,0,49,0,211,255,45,255,99,254,175,253,23,253,177,252,10,253,229,253,193,254,167,255,76,0,35,0,53,255,132,254,206,253,151,253,228,253,146,254,13,255,23,255,177,
254,48,254,210,253,221,253,87,254,225,254,54,255,99,255,81,255,235,254,197,254,230,254,244,254,78,255,0,255,81,254,33,253,63,252,139,251,113,251,217,251,47,253,188,254,16,0,216,0,47,
1,255,0,182,0,101,0,94,0,54,0,255,255,115,255,237,254,114,254,109,254,156,254,2,255,140,255,50,0,148,0,179,0,104,0,185,255,209,254,222,253,107,253,1,253,189,252,240,252,56,
253,181,253,49,254,210,254,22,255,254,254,232,254,188,254,195,254,142,254,67,254,180,253,73,253,243,252,6,253,160,253,79,254,235,254,58,255,151,255,195,255,14,0,162,0,234,0,228,0,158,
0,234,255,245,254,236,253,196,252,2,252,109,251,128,251,245,251,190,252,161,253,123,254,237,254,229,254,186,254,28,254,53,253,83,252,126,251,247,250,244,250,139,251,87,252,21,253,119,253,134,
253,50,253,195,252,93,252,8,252,56,252,22,253,179,253,207,253,160,253,217,252,214,251,20,251,225,250,208,250,144,250,243,249,114,249,57,249,54,249,174,249,112,250,65,251,45,252,23,253,186,
253,10,254,215,253,78,253,167,252,57,252,91,252,212,252,119,253,233,253,208,253,152,253,67,253,49,253,121,253,4,254,5,255,229,255,143,0,96,0,234,255,78,255,69,254,175,253,16,254,16,
255,225,255,8,1,57,2,247,2,62,3,60,3,72,2,17,1,12,0,47,255,63,255,69,255,48,0,60,1,139,2,113,3,192,3,217,3,148,3,134,3,243,2,160,2,155,2,195,2,154,
2,181,2,185,2,162,2,18,3,191,3,22,4,6,4,98,3,253,2,224,2,211,2,121,3,245,3,102,4,7,5,193,4,138,4,43,4,213,3,83,3,129,3,121,3,149,3,152,3,109,
3,224,3,192,3,160,3,137,3,32,3,123,2,31,2,82,2,251,2,93,4,109,5,152,5,121,5,70,4,24,3,196,1,39,1,14,1,170,1,185,2,154,3,38,4,84,4,181,3,194,
2,67,2,184,1,115,1,243,1,121,2,87,3,102,3,157,3,162,3,95,3,37,3,219,2,89,2,0,2,36,2,254,2,44,4,93,5,35,6,136,6,197,5,207,4,198,3,248,2,215,
2,33,3,126,3,103,4,31,5,127,5,123,5,111,5,43,5,185,4,140,4,59,4,190,3,21,4,229,3,98,4,125,4,144,4,252,3,102,3,234,2,52,2,255,1,247,1,78,2,45,
3,98,4,99,5,23,6,216,5,21,5,152,3,234,1,188,0,53,0,102,0,241,0,249,1,252,2,201,3,118,4,52,4,210,3,183,2,77,2,139,1,175,1,35,2,219,2,120,3,200,
3,103,3,186,2,182,1,213,0,114,0,158,0,41,1,86,2,201,2,55,3,101,3,82,3,92,3,78,3,38,3,61,3,116,3,179,3,188,3,187,3,164,3,170,3,231,3,240,3,154,
3,75,3,142,2,129,2,97,2,217,1,119,1,97,1,117,1,71,1,252,0,67,0,156,255,5,255,187,254,250,254,204,255,78,0,194,0,212,0,150,0,246,255,128,255,90,255,146,255,205,
255,177,255,223,255,246,255,205,255,167,255,204,254,40,254,184,253,189,253,91,254,49,255,16,0,174,0,223,0,211,0,2,1,160,1,122,2,97,2,197,1,153,0,40,255,180,253,107,252,83,
252,62,253,168,254,215,0,233,2,88,4,54,5,92,5,140,4,34,4,123,3,221,2,18,2,147,1,43,1,218,0,149,0,172,0,215,0,240,0,168,1,225,1,176,1,145,1,232,0,128,
0,16,0,108,255,0,255,165,254,86,254,9,254,235,253,49,254,7,255,63,0,133,1,147,2,50,3,40,3,118,2,120,1,191,0,83,0,79,0,141,0,210,0,69,1,202,1,249,1,193,
1,116,1,44,1,252,0,143,0,37,0,27,0,56,0,7,0,34,0,4,0,37,255,61,254,64,253,145,252,97,252,175,252,158,253,246,254,10,0,167,0,200,0,117,0,199,255,127,254,4,
253,31,252,231,251,43,252,9,253,214,253,98,254,177,254,5,255,248,254,25,255,2,255,158,254,106,254,45,254,16,254,124,254,114,255,101,0,181,0,195,0,59,0,119,255,148,254,137,253,194,
252,194,252,27,253,207,253,147,254,37,255,18,255,114,254,139,253,126,252,252,251,246,251,111,252,184,252,44,253,184,253,84,254,135,254,32,254,69,253,34,252,214,250,23,250,218,249,126,250,176,
251,36,253,227,254,17,0,23,1,98,1,220,0,14,0,10,255,205,253,219,252,141,252,216,252,100,253,91,254,71,255,120,255,99,255,138,255,208,255,32,0,40,0,67,0,238,255,204,255,44,
255,221,254,220,254,14,255,87,255,92,255,45,255,176,254,6,254,94,253,72,253,171,253,110,254,45,255,211,255,11,0,248,255,117,255,228,254,74,254,61,253,125,252,197,252,89,253,91,254,98,
255,96,0,25,1,161,1,47,1,161,0,253,255,112,255,237,254,59,255,188,255,95,0,244,0,89,1,2,1,95,0,131,255,227,254,208,254,34,255,177,255,230,255,250,255,243,255,197,255,212,
255,159,255,208,255,242,255,140,0,181,0,193,0,40,0,116,255,184,254,35,254,248,253,254,253,132,254,75,255,233,255,62,0,120,0,26,0,122,255,200,254,83,254,232,253,160,253,107,253,248,
252,144,252,50,252,32,252,34,252,122,252,117,253,81,254,209,254,251,254,134,254,53,254,248,253,110,253,3,253,198,252,225,252,45,253,155,253,226,253,27,254,30,254,253,253,237,253,192,253,158,
253,8,254,95,254,155,254,190,254,168,254,74,254,248,253,162,253,79,253,216,252,204,252,204,252,100,253,68,254,234,254,51,255,175,254,202,253,241,252,45,252,98,251,75,251,146,251,62,252,2,
253,203,253,56,254,72,254,204,253,239,252,133,252,27,252,242,251,38,252,110,252,58,253,19,254,193,254,77,255,73,255,68,255,191,254,226,253,71,253,104,252,209,251,112,251,230,251,115,252,196,
253,228,254,185,255,146,0,148,0,64,0,66,255,48,254,98,253,221,252,193,252,173,252,4,253,246,252,60,253,72,253,83,253,152,253,167,253,107,253,220,253,87,254,5,255,146,255,123,0,232,
0,226,0,63,0,252,255,194,255,173,255,49,0,196,0,62,1,75,1,14,1,233,0,164,0,165,0,13,1,51,2,243,2,6,4,82,4,90,4,82,4,82,4,225,3,148,3,75,3,92,
3,174,3,214,3,199,3,191,3,174,3,201,3,49,4,71,4,123,4,87,4,211,3,241,2,84,2,43,2,122,2,253,2,165,3,83,4,128,4,3,4,162,3,252,2,237,1,74,1,1,
1,37,1,177,1,121,2,85,3,51,4,17,5,252,4,122,4,197,3,223,2,165,2,32,3,121,3,161,3,238,3,217,3,62,3,110,2,234,1,221,1,28,2,185,1,158,1,10,1,78,
0,207,255,242,255,167,0,178,1,95,2,155,2,65,2,162,1,91,1,16,1,0,1,41,1,127,1,2,2,20,2,166,1,238,0,56,0,106,255,210,254,146,254,245,254,124,255,99,0,162,
0,45,0,90,255,129,254,95,254,110,253,97,252,40,253,89,253,56,253,99,253,249,252,51,252,225,252,250,252,73,253,33,254,125,254,4,254,25,254,141,253,176,252,26,252,160,251,102,251,97,
251,4,252,252,252,201,253,73,255,241,255,168,255,46,0,170,255,243,254,52,254,168,253,23,253,131,252,216,252,233,252,219,253,48,254,25,255,187,254,146,255,104,255,81,255,87,255,48,255,3,
255,142,254,197,254,11,255,112,255,10,0,156,0,46,1,36,1,35,1,110,0,14,0,141,255,103,254,81,254,195,253,189,253,207,253,103,254,210,254,109,255,248,255,142,255,62,255,118,254,38,
254,26,253,10,253,43,253,90,253,5,254,162,254,177,254,218,254,70,255,157,255,45,255,172,255,173,254,45,254,117,253,166,253,33,254,29,255,18,0,172,0,83,1,57,1,117,0,68,255,89,
254,193,253,134,253,158,254,221,254,59,255,89,255,158,255,219,255,129,255,62,0,158,0,48,1,111,1,185,1,225,0,63,1,171,0,205,255,140,255,36,255,182,254,144,255,1,0,157,0,198,
0,25,2,198,1,5,2,210,1,43,2,9,2,70,2,100,2,216,2,48,2,252,1,186,1,64,1,241,0,85,0,122,0,81,0,10,0,120,0,129,0,114,1,110,1,64,2,118,2,171,
2,125,2,194,2,138,2,182,1,150,1,143,0,49,0,85,255,64,255,197,254,25,255,118,255,71,0,108,1,96,2,231,2,134,3,66,4,245,3,189,3,137,3,228,2,94,2,243,1,5,
3,143,3,54,4,91,4,54,4,248,3,186,3,155,3,146,3,125,3,27,4,238,3,129,4,211,4,87,5,83,5,117,5,76,5,59,5,234,4,183,4,208,3,41,3,15,2,134,1,223,
1,37,2,242,2,188,3,75,4,208,4,76,5,250,4,75,5,180,4,156,4,190,3,47,3,213,2,40,2,163,1,3,1,101,0,59,0,205,255,17,0,211,0,188,1,25,3,235,3,36,
4,18,4,83,3,35,2,165,1,248,0,111,1,171,1,147,2,51,3,182,3,133,3,83,3,196,2,148,1,161,0,223,255,249,255,207,255,240,255,189,0,236,0,126,1,148,1,76,1,101,
1,46,1,9,1,173,0,101,0,208,255,130,255,236,254,48,254,38,254,223,253,86,254,141,254,81,255,103,255,160,255,53,0,56,1,149,1,179,1,58,1,158,0,40,255,216,253,77,253,240,
252,164,253,234,254,29,0,240,0,51,1,53,1,245,0,123,0,9,0,117,255,82,255,156,255,180,255,12,0,232,255,81,0,122,0,12,1,158,1,191,1,232,1,219,1,98,1,41,1,26,
0,107,255,212,254,241,254,219,254,69,255,2,0,115,0,4,1,31,1,149,0,1,0,223,254,209,253,7,253,147,252,126,252,93,252,162,252,111,253,248,253,56,254,233,253,153,253,246,252,239,
251,195,251,115,251,85,251,4,251,228,250,116,250,165,250,224,250,172,250,194,250,218,250,148,251,50,252,31,253,140,253,248,253,13,254,10,254,158,253,2,253,116,252,0,252,139,252,219,252,110,
253,248,253,123,253,83,253,106,252,98,252,139,252,105,253,20,254,226,254,121,254,92,254,32,253,233,251,152,250,38,250,106,250,225,250,81,251,197,251,232,251,220,251,234,251,49,252,186,251,77,
251,216,250,23,251,15,251,127,251,198,251,220,251,65,252,154,252,51,253,213,253,75,254,119,254,87,254,26,254,50,253,116,252,113,251,30,251,21,251,154,251,99,252,130,253,64,254,167,254,200,
254,135,254,250,253,137,253,103,253,102,253,80,253,147,253,207,253,195,253,247,253,133,254,95,255,232,255,91,0,162,0,81,0,33,0,209,255,195,255,242,255,107,0,116,0,124,0,44,0,0,
0,138,255,96,255,49,255,30,255,166,255,208,255,126,0,18,1,216,1,64,2,102,2,47,2,242,1,148,1,180,1,22,2,135,2,92,3,175,3,40,4,19,4,158,3,100,3,255,2,112,
2,185,1,185,1,254,1,105,2,226,2,65,3,228,3,50,4,102,4,164,4,86,4,19,4,229,3,17,4,64,4,71,4,3,4,255,3,165,3,26,3,218,2,118,2,123,2,96,3,145,
4,23,6,76,7,218,7,118,7,150,6,119,5,222,3,132,2,139,1,78,1,164,1,240,1,71,2,188,2,171,2,252,2,251,2,11,3,113,3,174,3,244,3,253,3,48,4,35,4,41,
4,110,3,217,2,40,2,195,1,166,1,131,1,184,1,210,1,91,2,161,2,54,3,3,4,43,4,97,4,23,4,13,4,185,3,164,3,64,3,149,2,27,2,88,1,246,0,185,0,169,
0,155,0,184,0,56,0,57,0,25,0,143,0,229,0,153,1,29,2,52,2,141,1,235,0,146,0,117,0,236,0,179,1,153,2,64,3,230,3,19,4,218,3,162,3,17,3,110,2,62,
2,36,2,86,2,152,2,33,3,79,3,96,3,70,3,249,2,191,2,104,2,208,1,39,1,200,0,123,0,64,0,247,255,150,255,33,255,217,254,158,254,141,254,159,254,197,254,28,255,254,
254,172,254,90,254,213,253,190,253,23,254,82,254,41,254,237,253,147,253,55,253,222,252,207,252,53,253,132,253,237,253,90,254,238,254,113,255,133,255,117,255,6,255,101,254,179,253,33,253,175,
252,135,252,26,252,20,252,40,252,130,252,187,252,51,253,143,253,16,254,61,254,234,253,183,253,30,253,113,252,232,251,166,251,116,251,79,251,149,251,125,251,192,251,86,252,62,253,48,254,138,
254,174,254,217,254,123,254,111,254,65,254,21,254,236,253,152,253,66,253,242,252,194,252,205,252,185,252,199,252,52,253,142,253,39,254,199,254,80,255,94,255,189,254,213,253,143,252,218,251,232,
250,194,250,68,251,47,252,39,253,196,253,218,253,133,253,221,252,227,251,12,251,233,250,68,251,240,251,186,252,169,253,144,254,113,255,168,255,86,255,120,254,38,254,190,253,179,253,216,253,218,
253,43,254,103,254,248,254,87,255,252,255,101,0,124,0,19,0,137,255,14,255,222,254,0,255,39,255,234,254,195,254,120,254,140,254,129,254,101,254,225,253,162,253,173,253,157,253,224,253,217,
253,103,254,100,254,118,254,33,254,64,254,8,254,46,254,238,253,47,254,112,254,177,254,221,254,18,255,58,255,116,255,204,255,22,0,68,0,138,0,251,0,153,1,226,1,189,1,165,1,139,
1,27,1,151,0,72,0,5,0,15,0,3,0,254,255,42,0,162,0,89,1,122,1,181,1,187,1,163,1,204,1,138,1,67,1,171,0,237,255,97,255,71,255,207,255,40,0,252,0,171,
1,192,1,121,1,83,1,116,1,108,1,129,1,139,1,115,1,76,1,222,0,91,0,51,0,15,0,60,0,88,0,138,0,233,0,7,1,40,1,229,0,156,0,74,0,40,0,47,0,167,
0,92,1,59,2,183,2,34,3,55,3,15,3,151,2,27,2,235,1,248,1,182,1,87,1,58,1,105,1,150,1,241,1,156,2,58,3,46,3,40,3,254,2,198,2,175,2,222,2,76,
3,229,3,85,4,114,4,94,4,9,4,145,3,254,2,194,2,81,2,24,2,91,2,74,2,186,2,183,2,158,2,192,2,197,2,2,3,152,3,95,4,174,4,242,4,240,4,182,4,145,
4,59,4,216,3,13,3,56,2,74,1,87,0,225,255,255,255,35,0,196,0,250,0,116,1,166,1,133,1,27,1,88,0,197,255,29,255,206,254,161,254,197,254,206,254,213,254,178,254,122,
254,64,254,33,254,16,254,3,254,91,254,148,254,13,255,124,255,46,255,215,254,111,254,190,253,10,253,95,252,32,252,28,252,253,251,249,251,12,252,89,252,14,253,170,253,11,254,98,254,60,
254,250,253,214,253,195,253,143,253,170,253,199,253,39,254,101,254,31,254,184,253,82,253,180,252,0,252,228,251,244,251,146,252,237,253,77,255,113,0,7,1,75,1,64,1,30,1,11,1,177,
0,75,0,119,0,113,0,44,0,245,255,207,255,174,255,130,255,143,255,199,255,176,255,139,255,48,255,254,254,173,254,111,254,87,254,142,254,208,254,34,255,112,255,27,255,194,254,15,254,224,
253,169,253,181,253,44,254,219,254,159,255,115,0,196,0,28,1,83,1,144,1,78,1,254,0,188,0,37,0,143,255,55,255,52,255,134,255,25,0,246,0,231,1,174,2,248,2,252,2,185,
2,65,2,190,1,154,1,194,1,28,2,150,2,197,2,165,2,93,2,246,1,166,1,235,1,48,2,170,2,30,3,116,3,145,3,117,3,27,3,110,2,166,1,246,0,126,0,132,0,205,
0,89,1,159,1,196,1,233,1,66,2,163,2,7,3,77,3,129,3,96,3,144,2,142,1,30,0,173,254,102,253,206,252,162,252,229,252,48,253,187,253,75,254,135,254,101,254,2,254,114,
253,34,253,2,253,243,252,193,252,209,252,114,252,91,252,179,252,50,253,210,253,74,254,107,254,94,254,4,254,8,254,54,254,171,254,42,255,144,255,20,0,92,0,108,0,47,0,211,255,133,
255,4,255,179,254,115,254,84,254,211,253,131,253,24,253,161,252,25,252,169,251,66,251,209,250,114,250,38,250,38,250,109,250,131,250,227,250,159,251,137,252,122,253,34,254,234,254,113,255,201,
255,240,255,30,0,56,0,234,255,78,255,173,254,63,254,56,254,93,254,208,254,84,255,208,255,187,255,166,255,73,255,52,255,30,255,95,255,167,255,250,255,101,0,124,0,155,0,105,0,85,
0,245,255,120,255,227,254,93,254,9,254,143,253,77,253,94,253,189,253,35,254,28,254,15,254,225,253,9,254,37,254,137,254,126,254,73,254,1,254,217,253,172,253,167,253,10,254,162,254,66,
255,240,255,94,0,14,1,148,1,64,2,3,3,147,3,151,3,16,3,128,2,147,1,187,0,137,0,130,0,163,0,240,0,208,0,145,0,250,255,66,255,85,254,203,253,85,253,46,253,102,
253,183,253,1,254,110,254,76,254,55,254,74,254,171,254,169,254,112,254,102,254,91,254,168,254,255,254,106,255,185,255,236,255,34,0,90,0,187,0,2,1,176,1,90,2,20,3,136,3,155,
3,112,3,201,2,9,2,221,0,228,255,56,255,10,255,42,255,184,255,75,0,56,1,233,1,46,2,61,2,247,1,213,1,93,1,248,0,174,0,158,0,83,0,135,0,228,0,20,1,66,
1,113,1,103,1,85,1,61,1,37,1,81,1,146,1,193,1,246,1,60,2,125,2,149,2,209,2,187,2,191,2,218,2,237,2,145,2,52,2,178,1,240,0,160,0,60,0,46,0,81,
0,176,0,227,0,73,1,166,1,240,1,21,2,216,1,76,1,173,0,57,0,186,255,173,255,145,255,202,255,117,0,65,1,18,2,26,3,160,3,250,2,55,2,204,0,23,0,235,255,53,
0,12,1,174,1,180,2,89,3,115,3,114,3,208,2,245,1,182,1,129,1,140,1,177,1,186,1,29,2,246,1,13,2,252,1,206,1,248,1,229,1,201,1,35,1,124,0,181,255,205,
255,38,255,169,255,170,255,117,0,205,0,128,1,131,1,185,1,212,1,201,1,22,2,186,1,203,1,135,1,35,1,229,0,226,0,43,1,135,1,28,2,232,1,123,2,58,2,0,2,236,
1,106,2,19,2,145,2,48,2,79,2,207,1,243,1,126,1,174,1,165,1,6,2,105,2,150,2,93,2,119,2,195,1,46,1,74,0,24,0,55,0,76,0,78,0,147,0,133,0,168,
0,239,0,3,1,254,0,88,1,89,1,176,1,110,1,161,1,168,1,67,2,83,2,131,2,53,2,49,2,122,1,220,0,142,0,110,0,223,255,12,0,86,0,72,0,241,0,179,1,68,
2,239,1,132,1,181,0,176,255,210,254,135,254,251,253,208,253,29,254,199,254,26,255,112,255,173,255,42,255,160,254,61,254,34,254,72,254,45,254,112,254,189,254,145,255,247,255,141,0,38,
1,33,1,49,1,233,0,158,0,35,0,255,255,240,255,38,0,109,0,129,0,6,1,66,1,1,1,114,0,195,255,30,255,184,254,186,254,191,254,140,255,210,255,105,0,106,0,24,0,85,
255,22,255,192,254,132,254,220,254,79,255,165,255,226,255,230,255,131,255,141,255,221,254,112,254,51,254,91,254,188,254,42,255,71,255,239,254,153,254,21,254,206,253,152,253,101,253,159,253,199,
253,165,253,131,253,199,253,255,253,148,254,163,254,205,254,134,254,63,254,213,253,140,253,125,253,119,253,207,253,38,254,130,254,189,254,208,254,205,254,158,254,124,254,69,254,78,254,134,254,56,
255,177,255,48,0,61,0,182,0,7,1,18,1,63,1,21,1,253,0,205,0,146,0,86,0,66,0,51,0,57,0,68,0,50,0,61,0,231,255,139,255,111,255,237,254,86,254,53,254,239,
253,19,254,45,254,18,254,107,254,203,254,45,255,148,255,242,255,58,0,89,0,112,0,224,0,19,1,93,1,169,1,241,1,215,1,175,1,11,1,138,0,26,0,208,255,189,255,92,0,219,
0,45,1,110,1,18,1,134,0,171,255,217,254,126,254,149,254,220,254,228,254,50,255,112,255,178,255,152,255,133,255,140,255,151,255,187,255,1,0,14,0,73,0,122,0,217,0,59,1,107,
1,179,1,122,1,31,1,174,0,140,0,147,0,159,0,172,0,163,0,160,0,202,0,192,0,172,0,154,0,165,0,217,0,69,1,181,1,249,1,234,1,54,2,77,2,50,2,134,1,16,
1,162,0,127,0,178,0,14,1,18,1,238,0,228,0,46,1,16,1,24,1,166,0,31,0,158,255,21,255,177,254,171,254,171,254,1,255,122,255,195,255,175,255,238,254,228,253,220,252,19,
252,150,251,127,251,200,251,200,251,214,251,169,252,255,252,232,252,145,252,54,252,235,251,250,251,72,252,104,252,142,252,227,252,13,253,134,253,85,253,63,253,21,253,9,253,41,253,103,253,78,
253,45,253,53,253,76,253,148,253,162,253,86,253,243,252,215,252,249,252,7,253,69,253,13,253,215,252,157,252,195,252,186,252,108,252,252,251,201,251,240,251,106,252,28,253,199,253,86,254,60,
255,144,255,178,255,100,255,149,254,162,253,249,252,152,252,182,252,20,253,109,253,163,253,19,254,47,254,8,254,157,253,83,253,77,253,237,253,107,254,23,255,132,255,152,255,55,255,184,254,44,
254,3,254,126,253,99,253,202,253,53,254,184,254,133,255,44,0,139,0,123,0,70,0,55,0,140,0,176,0,252,0,43,1,141,1,242,1,23,2,194,1,9,1,19,0,61,255,171,254,109,
254,215,254,180,255,227,0,82,2,71,3,231,3,179,3,233,2,14,2,58,1,85,0,217,255,22,0,26,1,80,2,115,3,29,4,69,4,224,3,100,3,27,3,220,2,188,2,106,2,250,
1,176,1,118,1,80,1,49,1,87,1,63,1,63,1,234,0,62,0,140,255,252,254,252,254,27,255,107,255,210,255,118,0,235,0,102,1,204,1,251,1,190,1,94,1,247,0,208,0,145,
0,132,0,190,0,43,1,134,1,222,1,31,2,88,2,45,2,250,1,106,1,33,1,249,0,23,1,33,1,76,1,33,1,203,0,106,0,227,255,91,255,216,254,170,254,131,254,216,254,13,
255,68,255,65,255,73,255,82,255,125,255,110,255,74,255,30,255,17,255,57,255,41,255,27,255,208,254,77,254,20,254,156,253,144,253,223,253,20,254,63,254,193,254,25,255,147,255,255,255,240,
255,136,255,217,254,39,254,173,253,119,253,125,253,87,253,83,253,51,253,54,253,103,253,140,253,30,254,149,254,74,255,147,255,166,255,199,255,173,255,38,255,183,254,201,254,219,254,53,255,250,
255,175,0,50,1,73,1,22,1,137,0,38,0,180,255,132,255,95,255,87,255,192,255,73,0,156,0,215,0,1,1,5,1,181,0,29,0,139,255,93,255,95,255,116,255,214,255,100,0,169,
0,167,0,83,0,213,255,81,255,18,255,55,255,174,255,98,0,77,1,15,2,144,2,127,2,115,2,49,2,248,1,178,1,176,1,217,1,176,1,174,1,250,1,101,2,166,2,196,2,2,
3,28,3,41,3,63,3,80,3,69,3,40,3,81,3,149,3,163,3,184,3,188,3,175,3,152,3,139,3,134,3,74,3,254,2,130,2,27,2,231,1,146,1,243,0,193,0,182,0,183,
0,232,0,50,1,46,1,245,0,202,0,173,0,173,0,109,0,30,0,249,255,204,255,182,255,180,255,134,255,81,255,83,255,155,255,244,255,74,0,166,0,139,0,205,0,209,0,239,0,132,
0,59,0,54,0,70,0,135,0,125,0,137,0,145,0,155,0,107,0,203,255,165,255,77,255,30,255,203,254,159,254,237,254,25,255,25,255,154,255,152,255,201,255,115,255,57,255,243,254,5,
255,75,255,142,255,17,0,171,0,224,0,250,0,226,0,236,0,214,0,127,0,116,0,89,0,106,0,96,0,51,0,153,0,231,0,132,1,13,2,95,2,218,2,55,3,215,2,50,2,104,
1,20,1,145,0,151,0,95,0,113,0,32,0,254,255,201,255,245,255,177,255,154,255,156,255,97,255,99,255,32,255,189,254,1,255,36,255,76,255,69,255,70,255,79,255,175,255,5,0,156,
0,209,0,40,1,124,1,211,1,18,2,111,2,106,2,127,2,63,2,229,1,184,1,202,0,167,0,238,0,56,1,181,1,236,1,39,2,196,1,139,1,185,1,188,1,138,1,13,1,136,
0,137,0,154,0,252,0,70,1,195,1,154,2,41,3,97,3,50,3,213,2,47,2,104,1,219,0,20,0,103,0,62,0,110,0,198,0,28,1,50,1,35,1,194,0,3,0,189,255,117,
255,121,255,94,255,156,255,173,255,163,255,160,255,144,255,177,255,124,255,81,255,19,255,145,254,99,254,177,254,41,255,20,0,35,1,211,1,23,2,190,1,130,1,162,0,219,255,69,255,89,
255,49,255,199,255,58,0,140,0,152,0,27,0,14,0,24,0,242,255,165,255,57,255,37,255,237,254,203,254,95,254,251,253,189,253,135,253,157,253,224,253,67,254,172,254,246,254,42,255,151,
255,234,255,58,0,5,0,49,0,219,255,106,255,225,254,219,254,64,255,215,255,172,0,7,1,83,1,169,0,197,255,158,254,38,254,36,254,165,254,52,255,228,255,201,0,119,1,193,1,220,
1,169,1,46,1,187,0,62,0,91,0,186,0,80,1,23,2,245,1,156,1,65,1,224,0,106,0,213,255,99,255,249,254,107,254,128,254,138,254,218,254,194,254,238,254,202,254,167,254,166,
254,160,254,2,255,87,255,138,255,27,0,154,0,75,0,191,255,210,254,179,254,124,254,157,254,34,255,9,0,238,0,54,1,155,1,141,1,57,1,234,0,24,0,30,255,111,254,25,254,220,
253,65,254,36,255,168,255,32,0,19,0,149,255,156,254,146,253,44,253,30,253,214,253,167,254,95,255,17,0,21,0,170,255,208,254,165,253,25,253,227,252,30,253,148,253,172,254,168,255,134,
0,221,0,137,0,216,255,73,255,201,254,166,254,20,255,117,255,253,255,95,0,214,0,246,0,12,1,188,0,94,0,153,255,210,254,65,254,249,253,4,254,64,254,146,254,222,254,80,255,194,
255,59,0,197,0,58,1,85,1,74,1,56,1,27,1,245,0,4,1,127,0,5,0,137,255,116,255,146,255,248,255,224,0,168,1,45,2,126,2,92,2,225,1,206,0,181,255,119,254,8,
254,186,253,178,253,15,254,127,254,199,254,46,255,159,255,139,255,153,255,139,255,150,255,148,255,169,255,231,255,107,0,159,0,255,0,44,1,72,1,246,0,129,0,22,0,27,0,92,0,152,
0,76,1,205,1,62,2,105,2,66,2,207,1,192,0,220,255,39,255,212,254,116,254,77,254,168,254,14,255,169,255,68,0,60,0,64,0,39,0,216,255,223,255,9,0,141,0,206,0,58,
1,140,1,129,1,54,1,59,1,35,1,82,1,188,1,103,2,244,2,117,3,181,3,180,3,254,2,234,1,236,0,93,0,44,0,121,0,62,1,41,2,195,2,37,3,69,3,182,2,238,
1,244,0,90,0,36,0,245,255,47,0,212,0,164,1,25,2,34,2,237,1,251,0,223,255,211,254,50,254,246,253,32,254,91,254,19,255,198,255,91,0,175,0,161,0,148,0,63,0,236,
255,180,255,56,255,2,255,231,254,5,255,43,255,103,255,240,255,134,0,229,0,19,1,14,1,203,0,129,0,75,0,63,0,15,0,1,0,195,255,88,255,48,255,191,254,154,254,106,254,121,
254,170,254,214,254,5,255,45,255,53,255,36,255,203,254,150,254,158,254,144,254,252,254,140,255,1,0,74,0,101,0,47,0,250,255,211,255,152,255,53,255,236,254,47,255,173,255,7,0,31,
0,200,255,31,255,48,254,33,253,58,252,249,251,81,252,179,252,123,253,38,254,191,254,227,254,221,254,146,254,24,254,207,253,171,253,220,253,244,253,233,253,253,253,17,254,69,254,100,254,160,
254,161,254,163,254,222,254,37,255,113,255,228,255,99,0,205,0,19,1,231,0,245,0,233,0,188,0,171,0,168,0,120,0,85,0,24,0,232,255,153,255,54,255,228,254,170,254,45,254,207,
253,108,253,172,252,230,251,99,251,48,251,176,251,119,252,161,253,105,254,41,255,165,255,166,255,135,255,75,255,105,255,160,255,14,0,163,0,128,1,81,2,235,2,38,3,19,3,215,2,96,
2,250,1,190,1,69,1,171,0,121,0,67,0,18,0,231,255,133,255,50,255,227,254,220,254,222,254,249,254,250,254,204,254,129,254,89,254,35,254,229,253,138,253,102,253,67,253,10,253,213,
252,188,252,92,253,12,254,203,254,50,255,126,255,155,255,189,255,225,255,234,255,230,255,207,255,180,255,164,255,138,255,106,255,79,255,66,255,59,255,71,255,84,255,126,255,129,255,111,255,66,
255,29,255,218,254,205,254,119,254,116,254,101,254,79,254,76,254,122,254,134,254,212,254,72,255,147,255,203,255,127,255,94,255,224,254,137,254,76,254,150,254,250,254,111,255,201,255,30,0,128,
0,165,0,178,0,146,0,76,0,13,0,219,255,162,255,96,255,51,255,35,255,84,255,160,255,10,0,98,0,129,0,124,0,42,0,208,255,131,255,42,255,241,254,215,254,225,254,209,254,198,
254,21,255,47,255,95,255,172,255,4,0,44,0,67,0,115,0,59,0,218,255,103,255,65,255,58,255,95,255,146,255,228,255,89,0,231,0,90,1,132,1,129,1,74,1,34,1,57,1,146,
1,13,2,173,2,39,3,94,3,91,3,254,2,146,2,5,2,171,1,69,1,41,1,83,1,202,1,24,2,35,2,243,1,128,1,188,0,39,0,142,255,81,255,136,255,211,255,14,0,120,
0,246,0,46,1,55,1,3,1,200,0,157,0,172,0,205,0,49,1,157,1,249,1,45,2,57,2,78,2,64,2,5,2,183,1,99,1,249,0,157,0,88,0,0,0,243,255,187,255,130,
255,74,255,23,255,68,255,162,255,253,255,52,0,70,0,24,0,174,255,96,255,62,255,81,255,173,255,37,0,121,0,158,0,181,0,116,0,76,0,86,0,160,0,21,1,176,1,29,2,143,
2,156,2,142,2,27,2,159,1,12,1,100,0,248,255,188,255,147,255,212,255,42,0,123,0,243,0,93,1,126,1,45,1,167,0,212,255,246,254,79,254,42,254,37,254,18,254,62,254,95,
254,179,254,12,255,89,255,121,255,142,255,60,255,208,254,84,254,5,254,222,253,224,253,80,254,214,254,97,255,165,255,176,255,186,255,176,255,171,255,196,255,1,0,112,0,252,0,107,1,153,
1,136,1,79,1,66,1,71,1,122,1,164,1,184,1,14,2,93,2,96,2,98,2,249,1,62,1,133,0,249,255,148,255,155,255,207,255,46,0,136,0,169,0,151,0,35,0,145,255,26,
255,9,255,228,254,250,254,43,255,130,255,217,255,1,0,208,255,174,255,77,255,34,255,236,254,251,254,16,255,77,255,142,255,199,255,234,255,251,255,12,0,219,255,182,255,103,255,73,255,70,
255,165,255,245,255,100,0,235,0,94,1,199,1,50,2,104,2,116,2,153,2,157,2,131,2,133,2,117,2,122,2,113,2,68,2,57,2,18,2,216,1,222,1,40,2,191,2,21,3,80,
3,140,3,130,3,87,3,49,3,243,2,146,2,34,2,149,1,243,0,118,0,58,0,65,0,150,0,241,0,46,1,58,1,42,1,28,1,37,1,16,1,42,1,52,1,33,1,28,1,254,
0,173,0,93,0,94,0,139,0,186,0,44,1,179,1,97,2,32,3,217,3,73,4,98,4,68,4,175,3,0,3,80,2,162,1,232,0,111,0,60,0,112,0,199,0,67,1,201,1,246,
1,240,1,206,1,148,1,68,1,227,0,207,0,176,0,149,0,101,0,116,0,96,0,59,0,58,0,64,0,96,0,162,0,249,0,111,1,184,1,230,1,157,1,10,1,128,0,14,0,154,
255,212,255,52,0,203,0,122,1,245,1,102,2,97,2,50,2,151,1,220,0,30,0,76,255,154,254,125,254,208,254,86,255,167,255,213,255,168,255,5,255,90,254,221,253,174,253,246,253,87,
254,226,254,119,255,240,255,252,255,173,255,18,255,147,254,59,254,39,254,75,254,168,254,104,255,2,0,124,0,125,0,16,0,82,255,102,254,225,253,90,253,15,253,254,252,102,253,158,253,7,
254,87,254,132,254,97,254,49,254,20,254,4,254,10,254,22,254,44,254,119,254,177,254,186,254,126,254,47,254,231,253,180,253,135,253,172,253,252,253,98,254,175,254,224,254,218,254,192,254,128,
254,88,254,46,254,80,254,77,254,149,254,163,254,230,254,224,254,157,254,12,254,139,253,25,253,254,252,7,253,34,253,115,253,219,253,126,254,216,254,218,254,229,254,246,254,29,255,139,255,211,
255,223,255,201,255,133,255,51,255,253,254,228,254,2,255,9,255,231,254,176,254,120,254,78,254,86,254,179,254,61,255,204,255,59,0,125,0,129,0,113,0,59,0,225,255,187,255,168,255,246,
255,214,0,163,1,119,2,42,3,126,3,96,3,216,2,45,2,160,1,78,1,254,0,219,0,222,0,11,1,6,1,239,0,216,0,155,0,25,0,182,255,58,255,44,255,117,255,249,255,177,
0,39,1,128,1,62,1,186,0,80,0,220,255,1,0,100,0,252,0,111,1,145,1,51,1,197,0,5,0,49,255,115,254,17,254,238,253,62,254,191,254,47,255,166,255,163,255,195,255,74,
255,236,254,137,254,38,254,12,254,211,253,236,253,254,253,75,254,137,254,214,254,203,254,197,254,179,254,159,254,185,254,227,254,78,255,212,255,115,0,170,0,224,0,150,0,100,0,10,0,222,
255,165,255,185,255,210,255,233,255,55,0,46,0,63,0,45,0,11,0,224,255,119,255,111,255,84,255,82,255,45,255,22,255,235,254,159,254,91,254,234,253,119,253,13,253,220,252,9,253,68,
253,168,253,7,254,72,254,115,254,118,254,54,254,177,253,255,252,133,252,20,252,235,251,4,252,94,252,51,253,30,254,130,254,201,254,180,254,133,254,47,254,39,254,67,254,126,254,194,254,181,
254,138,254,86,254,15,254,179,253,100,253,43,253,48,253,121,253,218,253,133,254,241,254,64,255,121,255,84,255,33,255,202,254,190,254,170,254,210,254,42,255,121,255,239,255,92,0,145,0,156,
0,111,0,100,0,41,0,17,0,235,255,151,255,127,255,77,255,25,255,196,254,119,254,33,254,130,253,21,253,196,252,184,252,175,252,27,253,120,253,193,253,62,254,189,254,37,255,190,254,219,
254,68,254,241,253,220,253,44,254,133,254,41,255,194,255,49,0,109,0,92,0,95,0,105,0,123,0,120,0,123,0,140,0,214,0,33,1,97,1,188,1,215,1,219,1,241,1,185,1,137,
1,13,1,28,1,16,1,50,1,245,0,4,1,195,0,95,0,143,0,91,0,79,0,72,0,185,0,110,0,34,1,62,1,130,1,101,1,88,1,65,1,55,1,225,1,113,1,237,1,100,
2,97,2,214,2,176,2,235,2,234,2,202,2,245,2,171,2,227,2,151,2,197,2,104,2,108,2,49,2,3,2,127,1,63,1,42,1,125,1,72,1,93,1,55,1,61,1,105,1,18,
2,5,2,180,2,198,2,188,2,78,2,32,2,127,1,231,0,196,0,70,0,230,255,238,255,79,0,104,0,249,0,50,1,160,1,175,1,201,1,148,1,47,1,247,0,143,0,140,0,88,
0,192,0,50,1,58,1,122,1,146,1,147,1,94,1,79,1,49,1,201,0,218,0,171,0,234,0,45,1,193,1,255,1,39,2,209,1,88,1,28,1,46,1,207,0,211,0,162,0,190,
0,171,0,239,0,208,0,245,0,47,1,35,1,84,1,155,1,120,1,48,1,102,1,12,1,220,0,121,0,60,0,229,255,223,255,182,255,189,255,226,255,45,0,83,0,164,0,182,0,172,
0,90,0,49,0,30,0,40,0,26,0,57,0,112,0,0,1,42,1,186,1,186,1,88,1,64,1,199,0,55,0,246,255,124,255,42,255,167,254,142,254,67,254,146,254,11,255,106,255,255,
255,131,0,187,0,181,0,230,0,229,0,219,0,217,0,145,0,86,0,184,255,89,255,36,255,208,254,8,255,44,255,130,255,179,255,140,0,38,1,139,1,3,2,242,1,124,1,2,1,122,
0,213,255,170,255,180,255,193,255,37,0,156,0,129,0,125,0,34,0,137,255,82,255,184,254,166,254,179,254,242,254,76,255,182,255,25,0,111,0,126,0,91,0,50,0,10,0,166,255,176,
255,117,255,60,255,191,254,17,255,246,254,35,255,174,255,113,0,84,1,188,1,29,2,19,2,231,1,116,1,9,1,90,0,86,0,44,0,142,0,166,0,168,0,185,0,90,0,29,0,248,
255,17,0,29,0,115,0,192,0,30,1,63,1,120,1,70,1,90,1,238,0,176,0,63,0,26,0,17,0,248,255,228,255,253,255,195,255,249,255,47,0,152,0,160,0,235,0,43,1,62,
1,118,1,144,1,156,1,120,1,155,1,109,1,135,1,124,1,141,1,212,1,213,1,211,1,225,1,187,1,82,1,30,1,202,0,230,0,187,0,179,0,0,1,25,1,94,1,117,1,86,
1,3,1,122,0,193,255,96,255,68,255,119,255,241,255,107,0,235,0,212,0,185,0,134,0,71,0,80,0,107,0,162,0,223,0,242,0,218,0,152,0,55,0,229,255,228,255,203,255,77,
0,191,0,86,1,165,1,222,1,188,1,26,1,189,0,37,0,183,255,34,255,250,254,187,254,149,254,176,254,231,254,56,255,166,255,34,0,72,0,193,0,215,0,254,0,155,0,40,0,163,
255,27,255,176,254,135,254,129,254,146,254,214,254,244,254,105,255,124,255,148,255,142,255,79,255,208,254,138,254,10,254,213,253,180,253,184,253,150,253,247,253,108,254,52,255,178,255,21,0,128,
0,95,0,46,0,182,255,120,255,43,255,33,255,97,255,217,255,65,0,159,0,210,0,203,0,200,0,200,0,125,0,95,0,32,0,246,255,247,255,24,0,108,0,102,0,37,0,174,255,4,
255,150,254,67,254,20,254,51,254,122,254,31,255,134,255,3,0,104,0,139,0,89,0,50,0,40,0,7,0,234,255,251,255,231,255,225,255,197,255,170,255,101,255,87,255,118,255,210,255,94,
0,223,0,85,1,131,1,107,1,50,1,228,0,147,0,49,0,7,0,209,255,205,255,200,255,236,255,178,255,215,255,255,255,237,255,72,0,86,0,102,0,45,0,17,0,206,255,229,255,32,
0,122,0,191,0,12,1,243,0,148,0,0,0,99,255,155,254,232,253,135,253,176,253,76,254,251,254,175,255,252,255,35,0,230,255,159,255,37,255,164,254,52,254,244,253,193,253,227,253,37,
254,101,254,103,254,109,254,94,254,90,254,80,254,138,254,219,254,15,255,36,255,36,255,233,254,172,254,29,254,135,253,23,253,184,252,162,252,193,252,231,252,54,253,186,253,29,254,79,254,96,
254,114,254,72,254,218,253,119,253,5,253,212,252,208,252,179,252,234,252,36,253,117,253,163,253,254,253,17,254,33,254,8,254,246,253,204,253,213,253,193,253,193,253,150,253,57,253,220,252,124,
252,70,252,8,252,14,252,68,252,150,252,225,252,95,253,160,253,151,253,149,253,115,253,109,253,114,253,118,253,147,253,173,253,149,253,123,253,46,253,33,253,60,253,160,253,37,254,171,254,9,
255,69,255,61,255,89,255,73,255,103,255,174,255,212,255,9,0,53,0,18,0,27,0,204,255,102,255,8,255,6,255,9,255,252,254,246,254,219,254,154,254,135,254,92,254,108,254,160,254,185,
254,161,254,147,254,118,254,53,254,216,253,190,253,235,253,89,254,20,255,197,255,137,0,19,1,104,1,142,1,106,1,74,1,84,1,107,1,138,1,171,1,135,1,119,1,96,1,83,1,30,
1,255,0,222,0,198,0,177,0,218,0,7,1,40,1,49,1,80,1,133,1,172,1,209,1,235,1,205,1,183,1,135,1,152,1,147,1,191,1,10,2,38,2,31,2,207,1,116,1,52,
1,254,0,228,0,29,1,99,1,165,1,221,1,230,1,235,1,178,1,120,1,46,1,230,0,169,0,152,0,146,0,121,0,135,0,160,0,197,0,221,0,212,0,159,0,56,0,1,0,3,
0,77,0,124,0,214,0,42,1,57,1,14,1,196,0,172,0,169,0,228,0,81,1,138,1,190,1,56,2,253,1,182,1,95,1,64,1,172,0,185,0,221,0,206,0,73,1,29,1,95,
1,246,0,235,0,216,0,184,0,166,0,143,0,99,0,108,0,8,0,36,0,243,255,171,255,121,255,164,255,220,255,3,0,13,0,74,0,47,0,107,0,150,0,190,0,52,1,73,1,70,
1,3,1,239,0,229,0,196,0,123,0,156,0,110,0,71,0,5,0,191,255,190,255,242,255,39,0,81,0,197,0,246,0,102,1,219,1,242,1,169,1,53,1,151,0,218,255,128,255,227,
254,175,254,216,254,192,254,6,255,57,255,141,255,117,255,249,254,199,254,98,254,220,253,189,253,180,253,123,253,161,253,0,254,42,254,104,254,106,254,218,254,146,254,158,254,179,254,131,254,153,
254,191,254,183,254,100,254,128,254,154,254,92,254,173,254,100,254,69,254,214,254,198,254,57,255,123,255,188,255,253,255,230,255,62,0,67,0,14,0,182,255,169,255,98,255,121,255,222,255,28,
0,117,0,143,0,245,0,4,1,12,1,179,0,228,0,177,0,177,0,225,0,33,1,20,1,23,1,235,0,135,0,202,255,119,255,60,255,76,255,153,255,240,255,160,0,7,1,37,1,55,
1,190,0,144,0,105,0,117,0,108,0,133,0,140,0,182,0,195,0,11,1,86,1,204,1,66,2,168,2,183,2,165,2,193,2,164,2,0,2,212,1,129,1,128,1,77,1,51,1,96,
1,94,1,157,1,148,1,246,1,227,1,243,1,105,2,133,2,118,2,38,2,62,2,9,2,220,1,153,1,149,1,103,1,21,1,188,0,57,0,195,255,167,255,1,0,39,0,165,0,15,
1,146,1,96,1,90,1,66,1,255,0,235,0,204,0,209,0,29,1,107,1,251,1,62,2,61,2,74,2,217,1,117,1,127,1,64,1,117,1,114,1,185,1,82,2,151,2,207,2,226,
2,190,2,125,2,250,1,107,1,211,0,92,0,30,0,66,0,94,0,253,0,119,1,201,1,200,1,217,1,143,1,91,1,15,1,131,0,139,0,68,0,93,0,36,0,8,0,174,255,167,
255,129,255,124,255,155,255,142,255,215,255,205,255,229,255,165,255,127,255,103,255,137,255,151,255,233,255,229,255,54,0,136,0,189,0,8,1,241,0,207,0,92,0,225,255,234,255,4,0,85,
0,235,0,80,1,92,1,95,1,19,1,194,0,91,0,48,0,33,0,252,255,240,255,225,255,198,255,210,255,153,255,154,255,139,255,175,255,209,255,23,0,101,0,148,0,226,0,238,0,22,
1,179,0,137,0,103,0,23,0,204,255,68,255,17,255,8,255,49,255,35,255,134,255,211,255,251,255,52,0,45,0,47,0,31,0,1,0,201,255,123,255,87,255,91,255,84,255,84,255,105,
255,116,255,150,255,183,255,191,255,226,255,20,0,71,0,122,0,179,0,161,0,90,0,224,255,126,255,72,255,33,255,79,255,132,255,188,255,230,255,47,0,68,0,107,0,123,0,159,0,156,
0,105,0,56,0,198,255,153,255,119,255,185,255,216,255,23,0,89,0,81,0,251,255,158,255,90,255,44,255,38,255,84,255,114,255,151,255,188,255,176,255,200,255,171,255,60,255,7,255,185,
254,146,254,197,254,73,255,185,255,253,255,95,0,85,0,31,0,175,255,45,255,240,254,213,254,230,254,67,255,206,255,41,0,132,0,197,0,178,0,162,0,156,0,136,0,105,0,66,0,45,
0,19,0,37,0,56,0,51,0,75,0,242,255,127,255,216,254,153,254,121,254,223,254,137,255,255,255,101,0,135,0,121,0,15,0,205,255,52,255,206,254,165,254,180,254,245,254,36,255,64,
255,74,255,61,255,76,255,62,255,102,255,84,255,90,255,136,255,175,255,182,255,223,255,213,255,182,255,158,255,101,255,6,255,150,254,94,254,41,254,241,253,28,254,92,254,225,254,113,255,1,
0,97,0,187,0,183,0,144,0,115,0,91,0,83,0,88,0,25,0,212,255,128,255,35,255,211,254,145,254,180,254,153,254,162,254,158,254,151,254,128,254,73,254,7,254,159,253,109,253,43,
253,40,253,93,253,185,253,41,254,113,254,185,254,230,254,26,255,90,255,97,255,62,255,26,255,250,254,14,255,21,255,79,255,113,255,193,255,237,255,229,255,158,255,101,255,5,255,251,254,252,
254,249,254,69,255,100,255,104,255,81,255,6,255,177,254,99,254,90,254,72,254,36,254,68,254,128,254,179,254,198,254,191,254,195,254,126,254,37,254,23,254,46,254,71,254,52,254,161,254,209,
254,39,255,100,255,112,255,66,255,237,254,101,254,40,254,185,253,206,253,7,254,49,254,134,254,215,254,39,255,16,255,42,255,78,255,89,255,203,255,23,0,133,0,56,0,205,255,183,255,132,
255,134,255,205,255,2,0,39,0,22,0,19,0,42,0,92,0,193,0,189,0,205,0,165,0,206,0,200,0,218,0,16,1,244,0,215,0,165,0,148,0,61,0,10,0,252,255,238,255,249,
255,11,0,90,0,121,0,127,0,136,0,44,0,217,255,148,255,177,255,221,255,26,0,145,0,22,1,74,1,160,1,193,1,237,1,221,1,214,1,162,1,106,1,84,1,98,1,195,1,228,
1,31,2,64,2,105,2,108,2,83,2,71,2,45,2,21,2,175,1,105,1,73,1,46,1,46,1,122,1,66,1,230,0,198,0,156,0,126,0,150,0,169,0,32,1,143,1,232,1,35,
2,112,2,157,2,131,2,157,2,122,2,16,2,161,1,86,1,8,1,0,1,243,0,27,1,8,1,251,0,195,0,94,0,7,0,161,255,133,255,217,255,250,255,5,0,29,0,39,0,5,
0,188,255,79,255,188,254,87,254,78,254,182,254,56,255,167,255,232,255,34,0,43,0,4,0,235,255,154,255,65,255,18,255,69,255,149,255,166,255,200,255,222,255,188,255,159,255,135,255,139,
255,124,255,179,255,59,0,132,0,166,0,238,0,26,1,46,1,245,0,146,0,86,0,23,0,5,0,31,0,54,0,46,0,41,0,56,0,20,0,10,0,184,255,181,255,154,255,87,255,83,
255,85,255,68,255,107,255,115,255,102,255,8,255,16,255,49,255,136,255,8,0,109,0,200,0,228,0,188,0,120,0,29,0,213,255,145,255,141,255,148,255,174,255,8,0,115,0,224,0,0,
1,175,0,113,0,81,0,42,0,54,0,128,0,228,0,2,1,6,1,239,0,13,1,31,1,53,1,64,1,18,1,215,0,166,0,181,0,179,0,165,0,220,0,15,1,7,1,0,1,23,
1,65,1,42,1,18,1,51,1,67,1,42,1,255,0,9,1,254,0,14,1,38,1,66,1,110,1,144,1,180,1,197,1,219,1,237,1,222,1,203,1,234,1,231,1,254,1,227,1,159,
1,113,1,53,1,52,1,71,1,93,1,150,1,180,1,215,1,208,1,241,1,210,1,170,1,165,1,151,1,134,1,157,1,101,1,44,1,24,1,55,1,44,1,98,1,169,1,229,1,21,
2,44,2,67,2,46,2,251,1,205,1,83,1,219,0,92,0,250,255,173,255,154,255,203,255,8,0,45,0,101,0,145,0,188,0,212,0,147,0,74,0,222,255,122,255,51,255,1,255,18,
255,77,255,104,255,150,255,25,0,209,0,97,1,155,1,157,1,90,1,224,0,133,0,70,0,17,0,242,255,228,255,209,255,173,255,176,255,231,255,209,255,182,255,116,255,79,255,57,255,67,
255,59,255,69,255,101,255,119,255,115,255,97,255,86,255,57,255,21,255,236,254,201,254,178,254,205,254,13,255,71,255,155,255,230,255,247,255,4,0,7,0,231,255,202,255,207,255,222,255,218,
255,223,255,208,255,150,255,86,255,32,255,248,254,250,254,15,255,56,255,65,255,85,255,120,255,94,255,77,255,84,255,40,255,234,254,192,254,166,254,203,254,41,255,117,255,177,255,48,0,117,
0,130,0,124,0,101,0,55,0,29,0,212,255,157,255,141,255,111,255,114,255,96,255,53,255,1,255,190,254,88,254,10,254,246,253,253,253,65,254,157,254,8,255,52,255,71,255,71,255,19,
255,210,254,145,254,110,254,64,254,93,254,100,254,159,254,229,254,18,255,110,255,129,255,154,255,166,255,159,255,143,255,101,255,52,255,7,255,244,254,191,254,193,254,193,254,217,254,237,254,255,
254,13,255,0,255,20,255,17,255,246,254,196,254,103,254,51,254,233,253,159,253,108,253,102,253,118,253,175,253,230,253,27,254,88,254,115,254,103,254,28,254,182,253,82,253,18,253,221,252,241,
252,69,253,153,253,192,253,251,253,7,254,234,253,244,253,223,253,191,253,166,253,132,253,143,253,191,253,22,254,112,254,149,254,138,254,100,254,50,254,253,253,179,253,96,253,51,253,97,253,198,
253,37,254,91,254,101,254,72,254,14,254,251,253,234,253,226,253,251,253,89,254,174,254,214,254,253,254,215,254,100,254,253,253,176,253,104,253,49,253,94,253,211,253,28,254,96,254,117,254,67,
254,58,254,43,254,6,254,234,253,210,253,229,253,3,254,66,254,163,254,215,254,211,254,193,254,189,254,243,254,95,255,181,255,252,255,67,0,124,0,132,0,77,0,237,255,108,255,252,254,174,
254,127,254,117,254,170,254,37,255,155,255,214,255,212,255,144,255,77,255,39,255,220,254,165,254,115,254,134,254,206,254,3,255,251,254,22,255,44,255,90,255,97,255,80,255,39,255,32,255,44,
255,100,255,131,255,188,255,189,255,186,255,168,255,152,255,144,255,142,255,138,255,127,255,117,255,139,255,183,255,210,255,228,255,2,0,28,0,16,0,236,255,220,255,200,255,193,255,217,255,254,
255,105,0,190,0,219,0,11,1,20,1,249,0,11,1,40,1,70,1,66,1,107,1,149,1,179,1,189,1,214,1,162,1,82,1,20,1,5,1,241,0,248,0,7,1,17,1,252,0,35,
1,63,1,111,1,127,1,106,1,79,1,45,1,58,1,122,1,190,1,248,1,37,2,39,2,79,2,127,2,68,2,0,2,203,1,211,1,209,1,251,1,252,1,247,1,1,2,253,1,187,
1,167,1,145,1,169,1,208,1,241,1,253,1,27,2,64,2,63,2,66,2,83,2,54,2,76,2,157,2,208,2,2,3,29,3,48,3,251,2,123,2,12,2,157,1,65,1,23,1,1,
1,37,1,88,1,150,1,183,1,198,1,213,1,196,1,192,1,160,1,129,1,119,1,104,1,35,1,241,0,219,0,227,0,27,1,125,1,216,1,46,2,110,2,156,2,156,2,95,2,23,
2,240,1,201,1,148,1,111,1,83,1,91,1,102,1,82,1,56,1,61,1,47,1,78,1,60,1,36,1,27,1,12,1,32,1,52,1,76,1,132,1,165,1,181,1,181,1,158,1,144,
1,146,1,154,1,181,1,196,1,204,1,187,1,151,1,121,1,83,1,64,1,62,1,125,1,210,1,11,2,40,2,41,2,253,1,194,1,129,1,53,1,218,0,154,0,166,0,193,0,207,
0,245,0,251,0,212,0,221,0,226,0,199,0,124,0,34,0,247,255,221,255,236,255,44,0,93,0,126,0,147,0,179,0,178,0,142,0,97,0,87,0,39,0,246,255,251,255,243,255,222,
255,252,255,235,255,245,255,188,255,224,255,165,255,140,255,122,255,172,255,151,255,249,255,4,0,79,0,95,0,175,0,213,0,145,0,106,0,96,0,106,0,114,0,139,0,182,0,151,0,58,
0,248,255,13,0,170,255,188,255,171,255,213,255,198,255,176,255,101,255,95,255,46,255,248,254,46,255,91,255,78,255,89,255,144,255,91,255,91,255,56,255,47,255,234,254,221,254,72,255,108,
255,180,255,204,255,153,255,113,255,110,255,23,255,20,255,20,255,32,255,71,255,159,255,59,255,81,255,34,255,43,255,241,254,248,254,219,254,243,254,81,255,160,255,195,255,244,255,26,0,206,
255,176,255,82,255,26,255,239,254,238,254,239,254,253,254,79,255,81,255,84,255,80,255,117,255,32,255,234,254,219,254,212,254,17,255,50,255,106,255,175,255,174,255,182,255,92,255,66,255,5,
255,7,255,46,255,54,255,132,255,220,255,19,0,17,0,103,0,123,0,111,0,36,0,8,0,247,255,209,255,173,255,175,255,183,255,194,255,222,255,252,255,32,0,234,255,193,255,133,255,51,
255,214,254,236,254,67,255,192,255,23,0,103,0,154,0,136,0,98,0,247,255,173,255,45,255,52,255,232,254,240,254,64,255,86,255,119,255,192,255,252,255,224,255,236,255,208,255,189,255,174,
255,119,255,40,255,254,254,206,254,156,254,121,254,156,254,113,254,209,254,17,255,49,255,99,255,63,255,24,255,238,254,234,254,234,254,191,254,234,254,199,254,218,254,5,255,37,255,104,255,115,
255,133,255,152,255,130,255,163,255,73,255,91,255,4,255,207,254,136,254,182,254,163,254,8,255,85,255,183,255,29,0,122,0,58,0,241,255,141,255,42,255,247,254,241,254,6,255,73,255,137,
255,169,255,208,255,186,255,194,255,130,255,66,255,48,255,5,255,27,255,14,255,78,255,44,255,88,255,118,255,120,255,145,255,136,255,148,255,185,255,208,255,210,255,197,255,213,255,229,255,192,
255,185,255,205,255,3,0,69,0,109,0,133,0,135,0,140,0,147,0,153,0,128,0,81,0,20,0,254,255,217,255,238,255,202,255,211,255,188,255,188,255,244,255,50,0,71,0,129,0,133,
0,127,0,117,0,114,0,47,0,249,255,237,255,213,255,164,255,99,255,52,255,24,255,11,255,249,254,45,255,15,255,250,254,218,254,180,254,155,254,169,254,187,254,233,254,21,255,43,255,136,
255,2,0,79,0,158,0,225,0,235,0,157,0,99,0,19,0,242,255,226,255,226,255,247,255,236,255,228,255,233,255,2,0,11,0,2,0,235,255,151,255,65,255,19,255,209,254,162,254,152,
254,196,254,241,254,63,255,170,255,208,255,225,255,254,255,243,255,214,255,134,255,105,255,112,255,157,255,189,255,238,255,13,0,20,0,50,0,79,0,96,0,138,0,132,0,146,0,86,0,10,
0,160,255,73,255,207,254,109,254,14,254,235,253,208,253,211,253,247,253,21,254,68,254,139,254,191,254,196,254,179,254,160,254,186,254,190,254,201,254,220,254,251,254,2,255,10,255,11,255,33,
255,18,255,253,254,245,254,251,254,21,255,39,255,77,255,147,255,200,255,19,0,71,0,96,0,67,0,196,255,65,255,185,254,74,254,12,254,253,253,255,253,111,254,226,254,16,255,114,255,227,
255,22,0,13,0,237,255,200,255,152,255,130,255,80,255,76,255,64,255,72,255,158,255,219,255,2,0,18,0,22,0,10,0,237,255,23,0,25,0,46,0,71,0,79,0,39,0,0,0,188,
255,153,255,113,255,115,255,108,255,141,255,170,255,190,255,201,255,241,255,12,0,1,0,233,255,6,0,79,0,157,0,219,0,12,1,45,1,41,1,255,0,243,0,9,1,4,1,43,1,122,
1,149,1,175,1,211,1,198,1,156,1,110,1,113,1,94,1,48,1,32,1,22,1,7,1,246,0,240,0,9,1,13,1,8,1,4,1,1,1,11,1,240,0,254,0,250,0,35,1,60,
1,113,1,183,1,232,1,33,2,81,2,61,2,29,2,247,1,230,1,239,1,248,1,245,1,231,1,226,1,171,1,142,1,147,1,146,1,163,1,237,1,8,2,40,2,101,2,172,2,228,
2,249,2,246,2,202,2,150,2,102,2,101,2,92,2,45,2,8,2,247,1,236,1,237,1,219,1,205,1,177,1,87,1,18,1,213,0,188,0,190,0,216,0,227,0,205,0,212,0,221,
0,172,0,145,0,128,0,120,0,107,0,160,0,232,0,32,1,30,1,10,1,242,0,164,0,117,0,140,0,162,0,213,0,30,1,73,1,84,1,101,1,120,1,100,1,67,1,46,1,14,
1,236,0,234,0,238,0,230,0,212,0,209,0,218,0,222,0,221,0,215,0,174,0,121,0,62,0,232,255,189,255,190,255,183,255,213,255,247,255,45,0,84,0,80,0,65,0,21,0,204,
255,151,255,135,255,150,255,151,255,182,255,201,255,210,255,232,255,231,255,246,255,248,255,22,0,58,0,116,0,195,0,29,1,73,1,38,1,22,1,248,0,168,0,87,0,57,0,28,0,6,
0,36,0,91,0,164,0,195,0,188,0,188,0,191,0,177,0,146,0,106,0,81,0,43,0,23,0,19,0,51,0,109,0,163,0,230,0,25,1,49,1,30,1,5,1,242,0,198,0,164,
0,115,0,8,0,149,255,45,255,214,254,177,254,154,254,139,254,159,254,200,254,235,254,52,255,113,255,159,255,177,255,160,255,120,255,85,255,76,255,95,255,139,255,198,255,219,255,231,255,211,
255,150,255,98,255,44,255,73,255,131,255,217,255,15,0,74,0,78,0,29,0,210,255,137,255,104,255,106,255,148,255,189,255,236,255,246,255,232,255,197,255,133,255,60,255,221,254,160,254,126,
254,151,254,206,254,11,255,75,255,128,255,142,255,115,255,65,255,249,254,171,254,142,254,112,254,70,254,38,254,7,254,13,254,42,254,72,254,103,254,122,254,132,254,136,254,128,254,118,254,141,
254,165,254,225,254,7,255,19,255,50,255,79,255,121,255,134,255,111,255,108,255,99,255,88,255,53,255,41,255,7,255,7,255,74,255,104,255,89,255,152,255,196,255,221,255,71,0,56,0,78,
0,86,0,21,0,229,255,235,255,202,255,160,255,110,255,137,255,118,255,96,255,130,255,122,255,170,255,135,255,127,255,94,255,127,255,135,255,106,255,126,255,175,255,218,255,8,0,46,0,238,
255,4,0,190,255,166,255,124,255,181,255,192,255,198,255,179,255,200,255,213,255,177,255,163,255,123,255,68,255,35,255,234,254,28,255,90,255,56,255,134,255,206,255,211,255,232,255,194,255,176,
255,229,255,238,255,193,255,34,0,250,255,47,0,119,0,103,0,132,0,103,0,102,0,72,0,15,0,14,0,15,0,18,0,249,255,236,255,4,0,26,0,42,0,88,0,105,0,182,0,181,
0,195,0,128,0,47,0,251,255,209,255,186,255,216,255,188,255,255,255,47,0,86,0,102,0,201,0,184,0,179,0,166,0,104,0,55,0,39,0,24,0,36,0,38,0,65,0,10,0,52,
0,98,0,151,0,204,0,145,0,122,0,65,0,215,255,218,255,190,255,190,255,231,255,254,255,124,0,225,0,225,0,5,1,1,1,197,0,234,0,106,0,113,0,101,0,182,0,40,1,172,
1,154,1,214,1,147,1,150,1,83,1,35,1,7,1,174,0,182,0,220,0,134,0,140,0,191,0,207,0,255,0,205,0,190,0,118,0,86,0,110,0,124,0,10,0,227,255,186,255,162,
255,122,255,118,255,197,255,248,255,55,0,62,0,100,0,126,0,171,0,151,0,150,0,100,0,67,0,32,0,248,255,196,255,164,255,190,255,163,255,132,255,41,255,237,254,220,254,248,254,254,
254,230,254,230,254,214,254,150,254,183,254,150,254,109,254,100,254,118,254,107,254,51,254,56,254,36,254,94,254,87,254,132,254,132,254,5,255,13,255,155,255,157,255,223,255,223,255,230,255,199,
255,212,255,151,255,212,255,143,255,150,255,119,255,122,255,143,255,81,255,145,255,183,255,172,255,107,255,87,255,42,255,59,255,12,255,76,255,85,255,49,255,81,255,101,255,83,255,37,255,31,
255,41,255,68,255,66,255,130,255,103,255,97,255,57,255,57,255,39,255,76,255,73,255,66,255,205,254,200,254,181,254,224,254,248,254,65,255,124,255,112,255,140,255,143,255,141,255,114,255,118,
255,56,255,78,255,85,255,88,255,58,255,44,255,43,255,56,255,84,255,186,255,19,0,101,0,176,0,183,0,185,0,178,0,191,0,157,0,116,0,85,0,77,0,68,0,83,0,106,0,139,
0,102,0,60,0,75,0,76,0,78,0,138,0,180,0,221,0,195,0,172,0,157,0,99,0,128,0,146,0,110,0,80,0,93,0,135,0,244,0,28,1,79,1,84,1,76,1,87,1,41,
1,46,1,69,1,30,1,41,1,31,1,93,1,103,1,83,1,93,1,68,1,10,1,242,0,151,0,124,0,95,0,127,0,116,0,121,0,157,0,182,0,189,0,172,0,151,0,142,0,110,
0,71,0,131,0,169,0,212,0,219,0,6,1,241,0,199,0,154,0,86,0,26,0,156,255,134,255,133,255,212,255,30,0,32,0,24,0,1,0,229,255,170,255,82,255,3,255,179,254,152,
254,162,254,234,254,46,255,74,255,62,255,14,255,240,254,159,254,124,254,90,254,93,254,152,254,180,254,1,255,78,255,122,255,149,255,171,255,163,255,134,255,143,255,126,255,76,255,63,255,59,
255,30,255,8,255,206,254,164,254,200,254,21,255,25,255,84,255,153,255,187,255,201,255,169,255,129,255,113,255,103,255,125,255,97,255,113,255,143,255,101,255,95,255,73,255,31,255,65,255,105,
255,179,255,10,0,53,0,54,0,31,0,237,255,191,255,153,255,112,255,71,255,72,255,61,255,75,255,55,255,39,255,42,255,59,255,134,255,186,255,228,255,247,255,13,0,62,0,49,0,32,
0,5,0,216,255,185,255,130,255,140,255,174,255,253,255,50,0,66,0,56,0,60,0,66,0,50,0,2,0,221,255,195,255,207,255,207,255,201,255,228,255,249,255,240,255,236,255,238,255,253,
255,53,0,22,0,6,0,244,255,240,255,224,255,232,255,241,255,239,255,250,255,13,0,50,0,71,0,74,0,47,0,28,0,251,255,198,255,156,255,150,255,183,255,242,255,65,0,148,0,250,
0,22,1,43,1,20,1,231,0,156,0,151,0,114,0,93,0,122,0,151,0,171,0,183,0,200,0,230,0,23,1,25,1,44,1,95,1,81,1,62,1,73,1,52,1,22,1,20,1,16,
1,226,0,221,0,3,1,30,1,85,1,113,1,111,1,91,1,111,1,99,1,114,1,141,1,173,1,169,1,159,1,114,1,78,1,37,1,6,1,223,0,233,0,226,0,249,0,30,1,66,
1,90,1,153,1,168,1,175,1,178,1,147,1,95,1,38,1,9,1,235,0,243,0,18,1,23,1,27,1,5,1,253,0,225,0,166,0,127,0,95,0,40,0,28,0,22,0,35,0,27,
0,11,0,229,255,199,255,177,255,169,255,214,255,18,0,106,0,148,0,187,0,175,0,141,0,96,0,32,0,202,255,110,255,33,255,237,254,197,254,188,254,186,254,192,254,218,254,252,254,30,
255,78,255,94,255,83,255,43,255,254,254,206,254,176,254,173,254,182,254,229,254,247,254,28,255,52,255,78,255,80,255,93,255,149,255,225,255,23,0,70,0,101,0,99,0,73,0,23,0,234,
255,219,255,201,255,196,255,214,255,238,255,236,255,247,255,227,255,220,255,199,255,186,255,137,255,127,255,158,255,176,255,174,255,197,255,191,255,185,255,174,255,125,255,102,255,73,255,31,255,29,
255,71,255,120,255,190,255,235,255,40,0,84,0,127,0,140,0,142,0,143,0,132,0,89,0,66,0,20,0,250,255,242,255,221,255,247,255,35,0,57,0,64,0,32,0,9,0,246,255,244,
255,215,255,177,255,171,255,151,255,128,255,141,255,102,255,65,255,49,255,89,255,144,255,212,255,44,0,113,0,155,0,204,0,207,0,197,0,178,0,156,0,126,0,99,0,60,0,37,0,28,
0,11,0,255,255,229,255,215,255,216,255,214,255,194,255,220,255,225,255,235,255,240,255,236,255,184,255,178,255,209,255,239,255,245,255,3,0,254,255,253,255,243,255,240,255,30,0,44,0,80,
0,106,0,87,0,65,0,17,0,234,255,213,255,218,255,208,255,206,255,232,255,246,255,238,255,217,255,177,255,124,255,73,255,53,255,71,255,153,255,235,255,53,0,112,0,151,0,174,0,144,
0,77,0,26,0,252,255,253,255,25,0,62,0,102,0,127,0,114,0,88,0,58,0,20,0,190,255,153,255,134,255,118,255,99,255,113,255,141,255,148,255,178,255,203,255,226,255,241,255,219,
255,228,255,216,255,226,255,216,255,208,255,196,255,187,255,161,255,155,255,174,255,206,255,193,255,233,255,229,255,229,255,216,255,214,255,199,255,171,255,155,255,165,255,141,255,136,255,158,255,174,
255,203,255,208,255,195,255,172,255,153,255,162,255,160,255,157,255,165,255,180,255,171,255,184,255,193,255,210,255,225,255,246,255,10,0,28,0,20,0,24,0,45,0,76,0,113,0,133,0,133,
0,98,0,73,0,65,0,62,0,87,0,121,0,151,0,189,0,218,0,250,0,255,0,236,0,196,0,123,0,28,0,209,255,158,255,142,255,139,255,159,255,196,255,245,255,61,0,123,0,145,
0,150,0,146,0,125,0,115,0,98,0,102,0,94,0,86,0,61,0,40,0,54,0,66,0,97,0,141,0,185,0,224,0,4,1,58,1,94,1,103,1,102,1,60,1,251,0,168,0,75,
0,16,0,246,255,3,0,49,0,86,0,119,0,144,0,165,0,178,0,199,0,200,0,213,0,222,0,221,0,205,0,203,0,175,0,139,0,107,0,84,0,0,0,180,255,116,255,117,255,112,
255,149,255,204,255,228,255,194,255,144,255,128,255,111,255,111,255,111,255,98,255,110,255,129,255,157,255,194,255,255,255,20,0,33,0,255,255,223,255,206,255,202,255,230,255,1,0,8,0,206,
255,160,255,111,255,92,255,81,255,89,255,100,255,104,255,90,255,98,255,132,255,164,255,182,255,209,255,193,255,175,255,157,255,155,255,164,255,169,255,173,255,170,255,174,255,205,255,238,255,13,
0,48,0,83,0,81,0,86,0,83,0,97,0,77,0,36,0,244,255,233,255,214,255,215,255,215,255,211,255,190,255,157,255,138,255,137,255,144,255,169,255,206,255,220,255,226,255,213,255,188,
255,196,255,184,255,212,255,214,255,240,255,6,0,245,255,242,255,223,255,225,255,233,255,219,255,196,255,152,255,124,255,96,255,118,255,164,255,214,255,241,255,19,0,29,0,27,0,248,255,226,
255,224,255,219,255,213,255,205,255,229,255,28,0,72,0,102,0,93,0,64,0,27,0,248,255,213,255,191,255,167,255,147,255,134,255,155,255,193,255,241,255,43,0,81,0,99,0,102,0,104,
0,100,0,114,0,107,0,80,0,50,0,20,0,0,0,237,255,203,255,174,255,173,255,190,255,204,255,248,255,35,0,69,0,113,0,131,0,106,0,73,0,36,0,9,0,250,255,245,255,13,
0,43,0,71,0,84,0,96,0,89,0,66,0,31,0,233,255,229,255,15,0,43,0,55,0,74,0,69,0,40,0,227,255,167,255,127,255,86,255,61,255,81,255,120,255,169,255,191,255,227,
255,10,0,54,0,93,0,124,0,125,0,98,0,60,0,28,0,234,255,215,255,197,255,160,255,94,255,28,255,211,254,173,254,157,254,165,254,191,254,231,254,18,255,81,255,116,255,129,255,120,
255,124,255,126,255,110,255,118,255,126,255,130,255,137,255,124,255,99,255,74,255,58,255,50,255,41,255,69,255,90,255,97,255,103,255,110,255,114,255,89,255,66,255,63,255,55,255,76,255,100,
255,87,255,51,255,2,255,221,254,182,254,164,254,135,254,105,254,86,254,95,254,143,254,207,254,15,255,76,255,111,255,148,255,176,255,195,255,175,255,127,255,74,255,35,255,13,255,247,254,0,
255,45,255,122,255,198,255,1,0,20,0,8,0,233,255,205,255,171,255,142,255,120,255,139,255,153,255,139,255,121,255,119,255,132,255,137,255,146,255,122,255,98,255,83,255,97,255,99,255,115,
255,151,255,173,255,179,255,143,255,97,255,60,255,51,255,89,255,177,255,250,255,57,0,103,0,117,0,92,0,30,0,237,255,178,255,134,255,125,255,138,255,166,255,212,255,249,255,15,0,29,
0,49,0,69,0,73,0,61,0,63,0,56,0,41,0,13,0,9,0,18,0,35,0,15,0,219,255,191,255,200,255,211,255,251,255,44,0,86,0,141,0,159,0,132,0,64,0,0,0,177,
255,111,255,68,255,63,255,104,255,160,255,223,255,16,0,42,0,67,0,91,0,104,0,113,0,113,0,111,0,111,0,90,0,88,0,84,0,75,0,58,0,37,0,19,0,14,0,249,255,253,
255,251,255,11,0,36,0,68,0,97,0,121,0,133,0,116,0,73,0,43,0,4,0,237,255,232,255,237,255,12,0,41,0,74,0,75,0,63,0,90,0,95,0,82,0,55,0,20,0,220,
255,180,255,158,255,142,255,145,255,148,255,165,255,196,255,207,255,252,255,46,0,54,0,47,0,13,0,236,255,219,255,215,255,189,255,145,255,140,255,159,255,174,255,183,255,213,255,238,255,9,
0,3,0,243,255,215,255,211,255,195,255,163,255,142,255,128,255,153,255,144,255,189,255,183,255,187,255,150,255,183,255,163,255,222,255,190,255,253,255,240,255,255,255,27,0,56,0,87,0,64,
0,81,0,19,0,238,255,245,255,212,255,226,255,199,255,234,255,213,255,233,255,220,255,222,255,232,255,226,255,250,255,225,255,5,0,5,0,17,0,252,255,255,255,191,255,203,255,204,255,208,
255,207,255,210,255,4,0,16,0,24,0,56,0,90,0,127,0,157,0,231,0,146,0,147,0,99,0,89,0,48,0,25,0,52,0,14,0,42,0,67,0,109,0,67,0,120,0,77,0,39,
0,42,0,251,255,4,0,9,0,10,0,19,0,9,0,32,0,20,0,52,0,48,0,64,0,72,0,51,0,62,0,41,0,44,0,23,0,38,0,58,0,57,0,74,0,33,0,58,0,70,
0,78,0,76,0,86,0,61,0,55,0,28,0,36,0,23,0,2,0,254,255,37,0,52,0,106,0,120,0,157,0,126,0,161,0,152,0,189,0,164,0,184,0,191,0,184,0,194,0,176,
0,194,0,207,0,230,0,3,1,31,1,85,1,61,1,51,1,254,0,221,0,166,0,147,0,179,0,179,0,223,0,212,0,14,1,247,0,22,1,253,0,223,0,224,0,185,0,205,0,195,
0,226,0,13,1,58,1,77,1,97,1,111,1,91,1,70,1,15,1,9,1,189,0,227,0,218,0,225,0,231,0,20,1,230,0,1,1,227,0,239,0,225,0,243,0,243,0,252,0,20,
1,62,1,57,1,72,1,7,1,245,0,197,0,215,0,239,0,29,1,99,1,121,1,77,1,52,1,242,0,171,0,133,0,105,0,95,0,143,0,152,0,215,0,0,1,20,1,2,1,226,
0,187,0,160,0,112,0,92,0,77,0,84,0,83,0,99,0,95,0,78,0,92,0,57,0,69,0,86,0,99,0,111,0,95,0,89,0,95,0,110,0,129,0,122,0,130,0,76,0,64,
0,43,0,62,0,57,0,99,0,109,0,119,0,93,0,82,0,89,0,83,0,92,0,96,0,102,0,124,0,105,0,135,0,129,0,146,0,140,0,152,0,163,0,165,0,177,0,181,0,185,
0,146,0,113,0,77,0,32,0,8,0,225,255,248,255,232,255,18,0,39,0,103,0,138,0,172,0,168,0,140,0,109,0,63,0,8,0,222,255,175,255,162,255,158,255,181,255,200,255,233,
255,245,255,231,255,227,255,181,255,190,255,185,255,192,255,162,255,157,255,186,255,190,255,189,255,188,255,166,255,137,255,134,255,137,255,170,255,183,255,204,255,215,255,229,255,222,255,239,255,5,
0,49,0,89,0,87,0,88,0,49,0,9,0,219,255,190,255,160,255,142,255,124,255,97,255,82,255,73,255,112,255,112,255,113,255,116,255,82,255,71,255,28,255,18,255,19,255,12,255,3,
255,0,255,17,255,39,255,51,255,84,255,106,255,112,255,99,255,100,255,81,255,67,255,29,255,252,254,211,254,192,254,180,254,193,254,184,254,212,254,238,254,238,254,17,255,30,255,60,255,65,
255,84,255,74,255,83,255,82,255,96,255,81,255,94,255,92,255,89,255,75,255,79,255,78,255,74,255,70,255,105,255,147,255,174,255,206,255,197,255,175,255,132,255,104,255,48,255,14,255,231,
254,219,254,199,254,198,254,224,254,21,255,75,255,141,255,209,255,35,0,67,0,107,0,96,0,77,0,43,0,9,0,238,255,229,255,213,255,197,255,176,255,144,255,95,255,62,255,33,255,60,
255,95,255,158,255,204,255,9,0,3,0,239,255,231,255,199,255,162,255,116,255,96,255,100,255,133,255,204,255,11,0,54,0,73,0,81,0,73,0,37,0,7,0,205,255,173,255,163,255,182,
255,193,255,224,255,233,255,234,255,210,255,205,255,224,255,246,255,38,0,111,0,156,0,200,0,214,0,202,0,142,0,58,0,223,255,148,255,111,255,104,255,127,255,166,255,224,255,6,0,33,
0,54,0,42,0,28,0,2,0,212,255,176,255,148,255,143,255,156,255,187,255,226,255,8,0,16,0,23,0,16,0,9,0,11,0,239,255,234,255,5,0,19,0,17,0,6,0,218,255,167,
255,137,255,119,255,119,255,141,255,181,255,220,255,11,0,29,0,13,0,209,255,173,255,118,255,98,255,83,255,90,255,105,255,127,255,154,255,191,255,225,255,253,255,15,0,41,0,90,0,129,
0,184,0,237,0,22,1,71,1,81,1,61,1,253,0,162,0,89,0,245,255,198,255,144,255,125,255,134,255,159,255,188,255,198,255,205,255,182,255,152,255,137,255,115,255,118,255,148,255,175,
255,199,255,216,255,222,255,224,255,225,255,239,255,223,255,219,255,216,255,217,255,207,255,236,255,36,0,91,0,119,0,116,0,84,0,51,0,15,0,250,255,254,255,40,0,70,0,106,0,113,
0,98,0,47,0,9,0,219,255,179,255,193,255,226,255,251,255,24,0,38,0,44,0,41,0,48,0,46,0,26,0,9,0,240,255,220,255,209,255,190,255,178,255,165,255,162,255,155,255,155,
255,154,255,155,255,156,255,140,255,123,255,118,255,123,255,120,255,110,255,104,255,116,255,127,255,122,255,105,255,96,255,96,255,107,255,143,255,184,255,212,255,242,255,243,255,238,255,218,255,211,
255,217,255,238,255,253,255,21,0,21,0,11,0,228,255,185,255,130,255,89,255,71,255,79,255,102,255,126,255,175,255,234,255,30,0,53,0,52,0,61,0,31,0,250,255,213,255,183,255,166,
255,153,255,173,255,197,255,217,255,251,255,23,0,43,0,67,0,107,0,121,0,128,0,141,0,138,0,113,0,77,0,18,0,239,255,217,255,188,255,177,255,179,255,200,255,214,255,251,255,16,
0,18,0,241,255,204,255,161,255,151,255,146,255,179,255,214,255,248,255,30,0,60,0,83,0,91,0,94,0,76,0,67,0,88,0,94,0,116,0,146,0,180,0,208,0,209,0,182,0,151,
0,114,0,70,0,42,0,255,255,219,255,201,255,183,255,159,255,142,255,128,255,116,255,108,255,101,255,117,255,142,255,176,255,196,255,197,255,189,255,174,255,180,255,195,255,222,255,253,255,23,
0,46,0,44,0,21,0,239,255,207,255,174,255,160,255,170,255,206,255,244,255,11,0,18,0,251,255,206,255,139,255,83,255,46,255,28,255,29,255,40,255,65,255,91,255,120,255,145,255,155,
255,151,255,164,255,170,255,193,255,211,255,229,255,231,255,218,255,167,255,125,255,73,255,67,255,67,255,66,255,112,255,160,255,195,255,233,255,247,255,224,255,207,255,168,255,133,255,108,255,127,
255,128,255,142,255,178,255,181,255,194,255,218,255,222,255,218,255,226,255,199,255,205,255,195,255,228,255,241,255,37,0,45,0,48,0,48,0,36,0,22,0,23,0,23,0,12,0,54,0,42,
0,46,0,29,0,27,0,18,0,25,0,40,0,61,0,87,0,101,0,122,0,130,0,113,0,106,0,92,0,46,0,25,0,7,0,4,0,3,0,43,0,63,0,96,0,83,0,94,0,76,
0,75,0,83,0,69,0,72,0,45,0,73,0,84,0,92,0,102,0,114,0,82,0,86,0,92,0,98,0,134,0,141,0,182,0,213,0,215,0,236,0,244,0,222,0,206,0,187,0,173,
0,173,0,163,0,169,0,164,0,180,0,161,0,135,0,128,0,121,0,124,0,158,0,152,0,155,0,174,0,164,0,173,0,158,0,150,0,146,0,147,0,121,0,129,0,105,0,130,0,140,
0,161,0,161,0,170,0,154,0,156,0,137,0,117,0,78,0,72,0,59,0,53,0,84,0,101,0,134,0,171,0,183,0,206,0,201,0,192,0,184,0,181,0,166,0,184,0,158,0,154,
0,143,0,155,0,132,0,143,0,137,0,167,0,143,0,184,0,164,0,187,0,206,0,222,0,221,0,199,0,212,0,195,0,184,0,176,0,193,0,176,0,214,0,229,0,225,0,246,0,242,
0,218,0,188,0,155,0,133,0,119,0,126,0,113,0,133,0,151,0,155,0,155,0,145,0,140,0,158,0,171,0,190,0,195,0,227,0,208,0,210,0,190,0,156,0,119,0,70,0,43,
0,36,0,34,0,68,0,88,0,132,0,134,0,117,0,112,0,109,0,96,0,63,0,32,0,2,0,221,255,190,255,189,255,180,255,194,255,219,255,249,255,28,0,44,0,66,0,75,0,71,
0,65,0,44,0,39,0,14,0,18,0,37,0,35,0,42,0,48,0,48,0,32,0,14,0,242,255,222,255,188,255,180,255,202,255,224,255,27,0,67,0,99,0,104,0,79,0,53,0,13,
0,245,255,225,255,234,255,244,255,6,0,31,0,46,0,58,0,53,0,45,0,24,0,14,0,240,255,1,0,11,0,33,0,60,0,69,0,82,0,74,0,78,0,53,0,57,0,56,0,67,
0,83,0,84,0,82,0,73,0,39,0,16,0,238,255,220,255,207,255,216,255,235,255,230,255,236,255,220,255,201,255,202,255,183,255,184,255,183,255,191,255,207,255,237,255,249,255,1,0,240,
255,225,255,207,255,183,255,172,255,174,255,188,255,183,255,182,255,191,255,191,255,208,255,203,255,200,255,209,255,211,255,239,255,9,0,40,0,54,0,66,0,64,0,37,0,245,255,216,255,160,
255,132,255,96,255,71,255,73,255,85,255,86,255,92,255,84,255,74,255,60,255,54,255,58,255,65,255,57,255,46,255,21,255,12,255,0,255,236,254,231,254,249,254,0,255,44,255,81,255,129,
255,156,255,155,255,146,255,131,255,111,255,94,255,69,255,29,255,13,255,10,255,25,255,50,255,73,255,98,255,99,255,89,255,82,255,69,255,69,255,86,255,122,255,173,255,209,255,225,255,234,
255,209,255,184,255,150,255,133,255,137,255,141,255,150,255,180,255,192,255,209,255,226,255,241,255,5,0,27,0,43,0,51,0,46,0,34,0,13,0,239,255,183,255,153,255,140,255,131,255,137,
255,165,255,189,255,195,255,181,255,173,255,165,255,165,255,171,255,171,255,169,255,163,255,167,255,175,255,183,255,173,255,166,255,144,255,131,255,110,255,97,255,86,255,95,255,105,255,126,255,149,
255,158,255,176,255,165,255,169,255,168,255,173,255,198,255,206,255,229,255,5,0,27,0,39,0,38,0,17,0,252,255,229,255,227,255,235,255,230,255,254,255,252,255,3,0,11,0,11,0,252,
255,227,255,208,255,202,255,170,255,168,255,164,255,179,255,200,255,211,255,214,255,216,255,213,255,218,255,226,255,218,255,224,255,232,255,248,255,254,255,238,255,219,255,225,255,220,255,224,255,211,
255,209,255,210,255,211,255,209,255,203,255,216,255,233,255,232,255,238,255,227,255,228,255,235,255,244,255,7,0,31,0,71,0,97,0,118,0,116,0,109,0,83,0,64,0,38,0,13,0,249,
255,239,255,231,255,243,255,4,0,12,0,23,0,19,0,4,0,253,255,249,255,252,255,2,0,8,0,9,0,17,0,12,0,254,255,226,255,209,255,195,255,181,255,166,255,165,255,181,255,222,
255,249,255,28,0,55,0,74,0,58,0,32,0,9,0,242,255,240,255,236,255,240,255,251,255,14,0,15,0,240,255,212,255,193,255,178,255,177,255,184,255,197,255,220,255,245,255,39,0,69,
0,80,0,73,0,51,0,13,0,243,255,241,255,250,255,18,0,41,0,67,0,94,0,96,0,89,0,76,0,62,0,36,0,17,0,13,0,31,0,33,0,18,0,5,0,3,0,237,255,220,
255,211,255,195,255,192,255,197,255,204,255,240,255,13,0,42,0,58,0,62,0,42,0,0,0,210,255,181,255,164,255,149,255,154,255,182,255,212,255,237,255,252,255,2,0,239,255,220,255,206,
255,197,255,196,255,188,255,216,255,242,255,249,255,251,255,246,255,244,255,241,255,222,255,186,255,170,255,152,255,166,255,171,255,198,255,218,255,232,255,240,255,243,255,228,255,205,255,196,255,182,
255,174,255,188,255,202,255,224,255,240,255,9,0,11,0,6,0,2,0,251,255,253,255,244,255,246,255,6,0,13,0,19,0,11,0,7,0,250,255,247,255,239,255,237,255,234,255,1,0,26,
0,52,0,72,0,84,0,72,0,55,0,43,0,40,0,32,0,43,0,83,0,114,0,151,0,165,0,165,0,159,0,159,0,143,0,125,0,131,0,134,0,141,0,149,0,157,0,167,0,183,
0,185,0,177,0,165,0,153,0,160,0,159,0,165,0,162,0,167,0,173,0,165,0,131,0,111,0,81,0,63,0,45,0,38,0,43,0,61,0,91,0,103,0,116,0,116,0,108,0,85,
0,73,0,64,0,64,0,61,0,54,0,52,0,55,0,44,0,44,0,54,0,60,0,62,0,38,0,14,0,242,255,231,255,221,255,210,255,226,255,235,255,226,255,220,255,215,255,213,255,217,
255,209,255,213,255,208,255,211,255,217,255,239,255,7,0,26,0,42,0,44,0,30,0,26,0,15,0,10,0,20,0,19,0,18,0,28,0,43,0,51,0,70,0,88,0,73,0,40,0,23,
0,17,0,255,255,253,255,2,0,13,0,23,0,40,0,50,0,40,0,34,0,33,0,33,0,32,0,33,0,33,0,21,0,7,0,251,255,225,255,208,255,201,255,199,255,200,255,198,255,210,
255,230,255,232,255,240,255,237,255,244,255,239,255,231,255,221,255,215,255,198,255,182,255,181,255,176,255,168,255,175,255,175,255,185,255,187,255,186,255,195,255,195,255,197,255,204,255,218,255,239,
255,242,255,232,255,216,255,198,255,204,255,213,255,217,255,221,255,220,255,226,255,232,255,240,255,1,0,8,0,7,0,0,0,2,0,9,0,13,0,11,0,3,0,252,255,238,255,225,255,202,
255,191,255,191,255,198,255,206,255,217,255,228,255,238,255,244,255,254,255,253,255,249,255,238,255,220,255,196,255,180,255,171,255,174,255,172,255,174,255,175,255,188,255,191,255,199,255,204,255,207,
255,220,255,238,255,243,255,239,255,227,255,223,255,216,255,218,255,224,255,239,255,1,0,20,0,50,0,69,0,76,0,80,0,77,0,64,0,51,0,31,0,15,0,16,0,29,0,52,0,65,
0,79,0,98,0,111,0,110,0,102,0,92,0,80,0,64,0,46,0,32,0,18,0,246,255,231,255,209,255,184,255,164,255,149,255,155,255,161,255,174,255,192,255,202,255,198,255,180,255,168,
255,168,255,171,255,189,255,197,255,198,255,202,255,209,255,221,255,234,255,242,255,242,255,232,255,214,255,212,255,212,255,229,255,6,0,24,0,26,0,14,0,5,0,251,255,228,255,197,255,158,
255,130,255,118,255,123,255,138,255,165,255,200,255,232,255,230,255,216,255,186,255,160,255,147,255,155,255,169,255,179,255,187,255,192,255,198,255,201,255,210,255,203,255,207,255,214,255,209,255,199,
255,207,255,222,255,232,255,221,255,200,255,173,255,167,255,180,255,193,255,209,255,216,255,194,255,183,255,184,255,179,255,171,255,164,255,151,255,128,255,121,255,133,255,153,255,179,255,201,255,207,
255,207,255,215,255,221,255,229,255,236,255,237,255,244,255,234,255,231,255,240,255,253,255,21,0,35,0,29,0,12,0,244,255,235,255,249,255,15,0,49,0,74,0,97,0,108,0,97,0,79,
0,58,0,52,0,61,0,72,0,89,0,98,0,103,0,111,0,121,0,130,0,129,0,109,0,69,0,28,0,244,255,223,255,206,255,190,255,174,255,153,255,145,255,143,255,147,255,155,255,161,
255,177,255,203,255,228,255,244,255,252,255,2,0,9,0,24,0,31,0,34,0,23,0,15,0,2,0,1,0,14,0,43,0,83,0,120,0,146,0,160,0,163,0,154,0,138,0,119,0,94,
0,74,0,59,0,53,0,54,0,43,0,33,0,34,0,39,0,45,0,53,0,51,0,44,0,34,0,13,0,242,255,221,255,216,255,218,255,223,255,221,255,224,255,221,255,210,255,197,255,205,
255,225,255,246,255,11,0,24,0,18,0,10,0,15,0,38,0,72,0,95,0,113,0,118,0,123,0,114,0,108,0,102,0,109,0,113,0,112,0,101,0,82,0,82,0,86,0,89,0,98,
0,92,0,74,0,54,0,35,0,40,0,48,0,69,0,79,0,83,0,98,0,97,0,94,0,90,0,88,0,78,0,66,0,51,0,35,0,21,0,16,0,20,0,32,0,40,0,36,0,30,
0,33,0,40,0,48,0,48,0,39,0,31,0,25,0,14,0,25,0,44,0,55,0,57,0,50,0,29,0,1,0,244,255,239,255,253,255,23,0,46,0,59,0,62,0,55,0,44,0,20,
0,245,255,222,255,210,255,217,255,227,255,243,255,10,0,35,0,56,0,75,0,83,0,86,0,88,0,100,0,112,0,124,0,135,0,128,0,118,0,120,0,110,0,106,0,109,0,112,0,113,
0,117,0,127,0,135,0,136,0,140,0,141,0,141,0,148,0,154,0,141,0,127,0,117,0,106,0,94,0,89,0,92,0,96,0,91,0,87,0,85,0,84,0,87,0,88,0,95,0,111,
0,122,0,130,0,132,0,126,0,111,0,90,0,67,0,55,0,48,0,56,0,77,0,99,0,113,0,123,0,121,0,100,0,77,0,52,0,34,0,11,0,6,0,4,0,12,0,15,0,16,
0,19,0,22,0,11,0,250,255,238,255,225,255,218,255,209,255,207,255,207,255,198,255,185,255,181,255,175,255,175,255,179,255,181,255,187,255,197,255,214,255,223,255,234,255,241,255,243,255,237,
255,234,255,231,255,234,255,237,255,240,255,251,255,251,255,255,255,0,0,254,255,251,255,252,255,250,255,237,255,224,255,198,255,178,255,176,255,187,255,206,255,213,255,212,255,212,255,205,255,208,
255,207,255,204,255,199,255,196,255,199,255,205,255,227,255,237,255,246,255,245,255,240,255,243,255,249,255,5,0,14,0,22,0,18,0,15,0,11,0,255,255,239,255,230,255,232,255,238,255,250,
255,251,255,1,0,4,0,4,0,254,255,252,255,237,255,217,255,204,255,195,255,197,255,210,255,226,255,239,255,240,255,235,255,223,255,222,255,220,255,220,255,213,255,199,255,191,255,186,255,183,
255,187,255,194,255,195,255,178,255,176,255,155,255,149,255,156,255,174,255,164,255,182,255,195,255,202,255,196,255,195,255,189,255,179,255,163,255,164,255,152,255,157,255,164,255,167,255,165,255,174,
255,167,255,165,255,169,255,177,255,179,255,191,255,204,255,210,255,211,255,215,255,219,255,232,255,235,255,240,255,230,255,222,255,201,255,204,255,173,255,178,255,174,255,191,255,189,255,201,255,194,
255,187,255,186,255,174,255,171,255,171,255,165,255,154,255,157,255,147,255,154,255,163,255,174,255,191,255,197,255,203,255,214,255,240,255,236,255,241,255,228,255,229,255,221,255,225,255,227,255,237,
255,230,255,242,255,233,255,240,255,235,255,241,255,222,255,224,255,208,255,212,255,213,255,198,255,195,255,200,255,208,255,209,255,210,255,204,255,184,255,173,255,160,255,166,255,170,255,184,255,190,
255,196,255,195,255,190,255,184,255,172,255,158,255,160,255,171,255,173,255,177,255,189,255,199,255,191,255,204,255,210,255,216,255,220,255,237,255,246,255,249,255,242,255,247,255,232,255,219,255,212,
255,205,255,208,255,211,255,231,255,237,255,238,255,252,255,12,0,13,0,7,0,6,0,248,255,236,255,222,255,219,255,223,255,234,255,233,255,228,255,221,255,207,255,206,255,208,255,200,255,205,
255,200,255,205,255,208,255,214,255,214,255,220,255,221,255,227,255,232,255,230,255,237,255,236,255,240,255,242,255,245,255,242,255,247,255,232,255,230,255,222,255,216,255,212,255,205,255,200,255,186,
255,188,255,187,255,201,255,211,255,213,255,231,255,233,255,248,255,250,255,8,0,8,0,12,0,17,0,26,0,24,0,22,0,15,0,19,0,29,0,38,0,46,0,44,0,40,0,34,0,32,
0,35,0,30,0,29,0,30,0,31,0,34,0,32,0,33,0,39,0,28,0,31,0,30,0,31,0,23,0,18,0,25,0,21,0,23,0,19,0,28,0,33,0,35,0,37,0,40,0,50,
0,56,0,57,0,58,0,56,0,52,0,50,0,47,0,45,0,42,0,38,0,41,0,38,0,43,0,37,0,32,0,35,0,39,0,34,0,26,0,26,0,23,0,30,0,25,0,24,0,24,
0,21,0,13,0,10,0,254,255,252,255,240,255,235,255,221,255,211,255,206,255,217,255,224,255,239,255,251,255,9,0,10,0,23,0,25,0,33,0,30,0,24,0,15,0,7,0,4,0,6,
0,7,0,17,0,15,0,27,0,30,0,33,0,35,0,37,0,27,0,36,0,28,0,26,0,23,0,31,0,28,0,29,0,25,0,16,0,14,0,2,0,255,255,251,255,255,255,8,0,12,
0,16,0,11,0,8,0,1,0,2,0,3,0,11,0,18,0,31,0,35,0,42,0,43,0,42,0,32,0,24,0,24,0,25,0,27,0,41,0,49,0,60,0,58,0,53,0,50,0,44,
0,40,0,38,0,36,0,33,0,37,0,34,0,40,0,43,0,32,0,19,0,12,0,254,255,248,255,241,255,246,255,247,255,245,255,245,255,243,255,245,255,247,255,244,255,244,255,233,255,227,
255,222,255,223,255,237,255,251,255,13,0,24,0,36,0,43,0,42,0,32,0,21,0,8,0,1,0,5,0,16,0,28,0,42,0,47,0,45,0,34,0,15,0,251,255,228,255,213,255,208,
255,219,255,232,255,252,255,9,0,18,0,15,0,6,0,251,255,242,255,235,255,231,255,227,255,233,255,232,255,240,255,236,255,235,255,237,255,234,255,231,255,231,255,230,255,239,255,246,255,248,
255,253,255,5,0,255,255,251,255,243,255,238,255,238,255,243,255,248,255,249,255,249,255,0,0,3,0,254,255,248,255,243,255,235,255,232,255,236,255,243,255,253,255,3,0,14,0,19,0,18,
0,20,0,12,0,7,0,251,255,248,255,252,255,0,0,6,0,10,0,11,0,13,0,14,0,18,0,23,0,27,0,34,0,40,0,41,0,42,0,42,0,38,0,36,0,21,0,16,0,7,
0,3,0,2,0,1,0,1,0,3,0,3,0,3,0,2,0,1,0,252,255,248,255,249,255,252,255,4,0,11,0,24,0,29,0,32,0,33,0,33,0,38,0,36,0,31,0,31,0,30,
0,29,0,32,0,38,0,43,0,48,0,49,0,45,0,40,0,33,0,28,0,22,0,19,0,20,0,24,0,26,0,21,0,23,0,20,0,13,0,8,0,2,0,253,255,251,255,3,0,7,
0,12,0,17,0,19,0,20,0,20,0,17,0,10,0,7,0,5,0,6,0,12,0,23,0,28,0,29,0,32,0,27,0,21,0,14,0,11,0,8,0,9,0,15,0,20,0,27,0,29,
0,32,0,32,0,25,0,20,0,10,0,255,255,246,255,244,255,248,255,247,255,252,255,251,255,249,255,243,255,235,255,230,255,226,255,226,255,228,255,233,255,235,255,240,255,237,255,235,255,229,
255,222,255,219,255,221,255,226,255,238,255,3,0,13,0,19,0,18,0,13,0,0,0,242,255,234,255,228,255,231,255,237,255,243,255,251,255,2,0,5,0,6,0,1,0,251,255,241,255,238,
255,232,255,228,255,225,255,222,255,221,255,223,255,226,255,226,255,226,255,224,255,223,255,226,255,234,255,242,255,252,255,2,0,4,0,5,0,255,255,251,255,244,255,238,255,233,255,229,255,227,
255,229,255,234,255,241,255,243,255,243,255,240,255,235,255,230,255,224,255,218,255,220,255,220,255,226,255,236,255,247,255,1,0,9,0,11,0,10,0,9,0,9,0,8,0,7,0,8,0,2,
0,250,255,244,255,240,255,240,255,242,255,250,255,255,255,12,0,16,0,18,0,19,0,15,0,15,0,11,0,8,0,1,0,249,255,246,255,242,255,241,255,244,255,251,255,255,255,255,255,4,
0,5,0,7,0,7,0,9,0,13,0,18,0,25,0,29,0,28,0,28,0,25,0,25,0,22,0,19,0,14,0,15,0,17,0,22,0,27,0,29,0,26,0,21,0,13,0,5,0,1,
0,253,255,252,255,252,255,253,255,255,255,0,0,6,0,10,0,13,0,15,0,16,0,13,0,9,0,10,0,9,0,10,0,13,0,17,0,20,0,20,0,23,0,24,0,26,0,31,0,30,
0,29,0,27,0,28,0,30,0,28,0,26,0,28,0,33,0,34,0,34,0,31,0,26,0,21,0,16,0,13,0,16,0,18,0,22,0,22,0,27,0,29,0,33,0,34,0,31,0,31,
0,22,0,24,0,25,0,16,0,16,0,9,0,255,255,250,255,246,255,242,255,242,255,247,255,250,255,252,255,250,255,250,255,249,255,246,255,246,255,248,255,246,255,248,255,253,255,251,255,0,
0,253,255,255,255,250,255,248,255,247,255,242,255,243,255,244,255,249,255,253,255,3,0,4,0,7,0,2,0,1,0,3,0,255,255,255,255,255,255,255,255,255,255,252,255,0,0,254,255,251,
255,250,255,249,255,244,255,242,255,241,255,241,255,244,255,244,255,246,255,250,255,248,255,247,255,238,255,237,255,228,255,223,255,219,255,216,255,212,255,210,255,211,255,219,255,219,255,221,255,219,
255,220,255,223,255,227,255,231,255,234,255,236,255,241,255,244,255,249,255,247,255,242,255,238,255,235,255,232,255,234,255,235,255,236,255,236,255,243,255,241,255,243,255,238,255,235,255,232,255,232,
255,234,255,233,255,234,255,231,255,231,255,234,255,234,255,234,255,237,255,241,255,241,255,244,255,246,255,247,255,249,255,245,255,247,255,245,255,249,255,248,255,249,255,252,255,253,255,255,255,2,
0,4,0,7,0,3,0,1,0,2,0,6,0,13,0,15,0,13,0,15,0,15,0,20,0,24,0,30,0,31,0,27,0,23,0,23,0,15,0,14,0,8,0,12,0,15,0,20,0,25,
0,26,0,28,0,26,0,21,0,13,0,4,0,1,0,254,255,251,255,249,255,247,255,248,255,252,255,254,255,254,255,253,255,251,255,252,255,255,255,253,255,0,0,1,0,7,0,12,0,11,
0,14,0,14,0,15,0,13,0,11,0,13,0,10,0,10,0,13,0,18,0,20,0,22,0,22,0,18,0,15,0,14,0,14,0,18,0,22,0,25,0,29,0,28,0,26,0,21,0,15,
0,7,0,0,0,255,255,252,255,4,0,8,0,10,0,13,0,10,0,8,0,5,0,1,0,253,255,249,255,247,255,247,255,246,255,250,255,252,255,2,0,4,0,3,0,2,0,3,0,2,
0,3,0,2,0,5,0,5,0,6,0,6,0,5,0,5,0,5,0,4,0,5,0,2,0,3,0,4,0,7,0,11,0,10,0,10,0,8,0,4,0,0,0,250,255,249,255,247,255,249,
255,249,255,255,255,2,0,3,0,6,0,6,0,5,0,6,0,2,0,3,0,2,0,6,0,6,0,9,0,9,0,8,0,5,0,4,0,2,0,1,0,2,0,4,0,6,0,8,0,12,
0,12,0,10,0,7,0,6,0,6,0,4,0,6,0,6,0,6,0,8,0,9,0,9,0,7,0,1,0,252,255,249,255,245,255,246,255,248,255,252,255,255,255,1,0,4,0,4,0,2,
0,253,255,248,255,245,255,246,255,244,255,248,255,250,255,253,255,255,255,1,0,255,255,251,255,251,255,248,255,249,255,250,255,253,255,3,0,6,0,8,0,11,0,11,0,12,0,9,0,8,
0,6,0,5,0,8,0,7,0,8,0,9,0,7,0,6,0,5,0,0,0,255,255,251,255,250,255,249,255,247,255,247,255,248,255,249,255,251,255,251,255,250,255,250,255,250,255,249,255,248,
255,248,255,252,255,251,255,254,255,2,0,1,0,1,0,255,255,254,255,253,255,252,255,255,255,1,0,4,0,6,0,6,0,7,0,5,0,5,0,5,0,4,0,4,0,2,0,5,0,1,
0,1,0,254,255,253,255,251,255,249,255,248,255,248,255,248,255,249,255,250,255,253,255,252,255,253,255,249,255,248,255,246,255,246,255,247,255,248,255,250,255,250,255,251,255,252,255,251,255,251,
255,248,255,247,255,248,255,248,255,249,255,252,255,252,255,254,255,254,255,254,255,252,255,251,255,250,255,249,255,250,255,250,255,254,255,253,255,253,255,254,255,254,255,254,255,255,255,255,255,255,
255,255,255,255,255,254,255,253,255,254,255,253,255,254,255,254,255,255,255,1,0,1,0,1,0,1,0,1,0,2,0,1,0,1,0,1,0,1,0,0,0,255,255,255,255,255,255,255,255,255,
255,0,0,0,0,1,0,2,0,1,0,2,0,3,0,1,0,3,0,1,0,2,0,1,0,1,0,1,0,0,0,1,0,1,0,1,0,1,0,1,0,1,0,2,0,1,0,2,0,2,
0,1,0,1,0,1,0,1,0,1,0,1,0,1,0,2,0,2,0,1,0,2,0,2,0,2,0,1,0,1,0,1,0,1,0,1,0,1,0,1,0,1,0,1,0,1,0,2,0,0,
0,1,0,1,0,1,0,1,0,1,0,1,0,1,0,1,0,0,0,0,0,0,0,1,0,255,255,1,0,255,255,1,0,0,0,0,0,1,0,255,255,1,0,255,255,0,0,0,0,0,
0,255,255,1,0,255,255,1,0,255,255,0,0,1,0,0,0,0,0,1,0,255,255,0,0,1,0,0,0,255,255,1,0,0,0,255,255,1,0,76,73,83,84,62,0,0,0,73,78,70,
79,73,67,82,68,11,0,0,0,49,57,57,56,45,48,56,45,50,52,0,0,73,69,78,71,6,0,0,0,74,101,114,114,121,0,73,83,70,84,16,0,0,0,83,111,117,110,100,32,70,
111,114,103,101,32,52,46,48,0,};
                return mdfire_bytes;
            }



    }
}
