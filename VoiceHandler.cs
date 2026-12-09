using System;
using System.Collections.Generic;
using UnityEngine;
using MelonLoader;
using GHPC;
using GHPC.AI;
using GHPC.Infantry;
using GHPC.State;
using GHPC.UI.Hud;
using GHPC.Vehicle;
using GHPC.Weapons;

namespace CanadianLeopards
{    
    public struct VoiceLine
    {
        public AudioClip clip;
        public string subtitle;
        public float subDuration;
        public float cooldownAdd;

        public VoiceLine(AudioClip clip, string subtitle, float subDuration)
        {
            this.clip = clip;
            this.subtitle = subtitle;
            this.subDuration = subDuration;
            cooldownAdd = 0f;
        }

        public VoiceLine(AudioClip clip, string subtitle, float subDuration, float cooldown)
        {
            this.clip = clip;
            this.subtitle = subtitle;
            this.subDuration = subDuration;
            cooldownAdd = cooldown;
        }
    }
    public class VoiceHandler : MonoBehaviour
    {
        private enum DegradedRange { Battle, OneFiveHundred, Estimated, NOTDEGRADED }

        public AudioSource commanderVox;
        public AudioSource gunnerVox;
        public AudioSource loaderVox;
        public SubtitleMessageQueue subtitler;
        public UnitAI unitAI;
        public UnitInfoBroker broker;
        public FireControlSystem FCS;
        public GHPC.Player.PlayerInput playerInput = GHPC.Player.PlayerInput.Instance;

        private Queue<VoiceLine> _commanderQueue = new Queue<VoiceLine>();
        private Queue<VoiceLine> _gunnerQueue = new Queue<VoiceLine>();
        private Queue<VoiceLine> _loaderQueue = new Queue<VoiceLine>();

        private bool _hasHEAT;
        private bool _traversing = false;
        private bool _steady = false;        
        private bool _laserLost = false;
        private GHPC.Camera.CameraSlot _gpsCam;
        private float _gunnerCooldown = 0f;
        private float _commanderCooldown = 0f;
        private float _loaderCooldown = 0f;
        private float _coaxCooldown = 0f;
        private float _traverseCooldown = 0f;
        private float _exclamationCooldown = 0f;
        private DegradedRange _degradedRange = DegradedRange.NOTDEGRADED;

        private GHPC.AI.Interfaces.ITarget _currentTarget;
        private GHPC.AI.Interfaces.ITarget _queuedTarget;
        private bool _loaderIncap = false;
        private bool _commanderIncap = false;
        private bool _panicked = false;

        public void Awake()
        {
            commanderVox = transform.Find("commander").GetComponent<AudioSource>();
            gunnerVox = transform.Find("gunner").GetComponent<AudioSource>();
            loaderVox = transform.Find("loader").GetComponent<AudioSource>();
            subtitler = CanadianLeopardsClass.gameManager.transform.Find("UIHUDCanvas/SubtitleGroup").GetComponent<SubtitleMessageQueue>();
            unitAI = transform.root.Find("Unit AI").GetComponent<UnitAI>();
            broker = transform.root.GetComponent<Vehicle>().InfoBroker;
            FCS = broker.FCS;
            _gpsCam = FCS.MainOptic.slot;

            _hasHEAT = transform.root.GetComponent<LoadoutManager>().
                _loadedAmmoList.AmmoClips[1].ClipType.MinimalPattern[0].AmmoType.ShortName == AmmoType.AmmoShortName.Heat;

            broker.WeaponFired += this.Firing;
            broker.AnnounceReloadSameClip += this.Reloaded;
            broker.AnnounceReloadChangedClip += this.Reloaded;
            broker.CurrentTargetChanged += this.NewTarget;
            broker.DangerousThreatDetected += this.DangerousThreat;
            broker.CrewMemberWounded += this.CrewmanWounded;
            broker.CrewMemberIncapacitated += this.CrewmanIncapacitated;
            broker.CrewCompartmentPenetrated += this.CompartmentPenetrated;
            broker.EvacuationCalled += this.Evacuation;
            CanadianLeopardsClass.gameManager.GetComponent<GHPC.Audio.AudioSettingsManager>().CrewVolumeChanged += this.SetVolume;

            int r1 = UnityEngine.Random.Range(-1, 2);
            int r2;
            int r3;
            if (r1 == 0) { r2 = 1; r3 = -1; } else if (r1 == -1) { r2 = 0; r3 = 1; } else { r2 = -1; r3 = 0; }

            commanderVox.pitch = 1f * (1f + (r1 / 20f));
            gunnerVox.pitch = 1f * (1f + (r2 / 20f));
            loaderVox.pitch = 1f * (1f + (r3 / 20f));

            float currentVolume = GHPC.Utility.SaveLoadUtility.PlayerConfigData.CrewVolume;            
            commanderVox.volume = currentVolume;
            gunnerVox.volume = currentVolume;
            loaderVox.volume = currentVolume;

            _loaderQueue.Enqueue(new VoiceLine(VoiceSet.SabotLoadedGunSafe[0, 1], "Sabot loaded, gun safe", 3f));
            _gunnerQueue.Enqueue(new VoiceLine(VoiceSet.BattleMainStartmode[0, 1], "Battle, main, start mode", 3f));
            _gunnerCooldown = 3f;
        }

        public void LateUpdate()
        {
            if (MissionStateController.CurrentState == MissionState.Planning) return;

            if (_gunnerCooldown < 0f) _gunnerCooldown = 0f;
            if (_gunnerCooldown > 0f) _gunnerCooldown -= Time.deltaTime;

            if (_commanderCooldown < 0f) _commanderCooldown = 0f;
            if (_commanderCooldown > 0f) _commanderCooldown -= Time.deltaTime;

            if (_loaderCooldown < 0f) _loaderCooldown = 0f;
            if (_loaderCooldown > 0f) _loaderCooldown -= Time.deltaTime;

            if (_coaxCooldown < 0f) _coaxCooldown = 0f;
            if (_coaxCooldown > 0f) _coaxCooldown -= Time.deltaTime;

            if (_traverseCooldown < 0f) _traverseCooldown = 0f;
            if (_traverseCooldown > 0f) _traverseCooldown -= Time.deltaTime;

            if (_exclamationCooldown < 0f) _exclamationCooldown = 0f;
            if (_exclamationCooldown > 0f) _exclamationCooldown -= Time.deltaTime;

            if (!gunnerVox.isPlaying && _gunnerCooldown == 0f && _gunnerQueue.Count > 0) GunnerPlay(_gunnerQueue.Dequeue());
            if (!commanderVox.isPlaying && _commanderCooldown == 0f && _commanderQueue.Count > 0) CommanderPlay(_commanderQueue.Dequeue());
            if (!loaderVox.isPlaying && _loaderCooldown == 0f && _loaderQueue.Count > 0) LoaderPlay(_loaderQueue.Dequeue());

            _panicked = broker.CrewArePanicked;
            _laserLost = FCS._laserDestroyed;

            if ((_traversing || _steady) && _traverseCooldown == 0f) TraverseSteadyOn();
            if (_currentTarget != null) {
                if (_currentTarget.Owner.InfoBroker.IsVisiblyOnFire || _currentTarget.Owner.InfoBroker.Neutralized) FinalTargetDestroyed();
                if (broker.CurrentTarget == null && unitAI._targetSensor._activeTargets.Count == 0) { 
                    _currentTarget = null;
                    CanadianLeopardsClass.gameManager.transform.Find("UIHUDCanvas/Compass").
                        GetComponent<GHPC.UI.Hud.Compass>().ClearCompassMarkers(); //fix for weird compass bug?
                    _traversing = false;
                    _steady = false;                    
                }
            }
            if (_queuedTarget != null)
                if (!_commanderIncap) {
                    if (_laserLost) CommanderDegradedTarget(); else CommanderAnnounceTarget(); } 
                else GunnerAnnounceTarget();
            if (broker.Neutralized || broker.IsVisiblyOnFire && _loaderQueue.Count == 0) { 
                UnregisterEvents();
                _gunnerQueue.Clear();
                _commanderQueue.Clear();
                _loaderQueue.Clear();
            }            
        }

        public void GunnerPlay(VoiceLine voiceLine)
        {            
            _gunnerCooldown += voiceLine.cooldownAdd;
            if (playerInput._unitAI != unitAI) return;
            gunnerVox.clip = voiceLine.clip;
            gunnerVox.Play();
            if (voiceLine.subtitle != " ") { subtitler.AppendMessage(voiceLine.subtitle, voiceLine.subDuration); }
        }

        public void CommanderPlay(VoiceLine voiceLine)
        {            
            _commanderCooldown += voiceLine.cooldownAdd;
            if (playerInput._unitAI != unitAI) return;
            commanderVox.clip = voiceLine.clip;
            commanderVox.Play();
            if (voiceLine.subtitle != " ") { subtitler.AppendMessage(voiceLine.subtitle, voiceLine.subDuration); }
        }

        public void LoaderPlay(VoiceLine voiceLine)
        {
            _loaderCooldown += voiceLine.cooldownAdd;
            if (playerInput._unitAI != unitAI) return;
            loaderVox.clip = voiceLine.clip;
            loaderVox.Play();
            subtitler.AppendMessage(voiceLine.subtitle, voiceLine.subDuration);
        }

        public void Firing(AmmoType ammo, LiveRound round)
        {           
            if (_coaxCooldown > 0f)  return;
            if (_currentTarget == null) return;

            int panic = _panicked ? 1 : 0; 
            int random = UnityEngine.Random.Range(0, 4);
            VoiceLine firingNow = new VoiceLine(VoiceSet.FiringNow[panic, random], "Firing now!", 3f);

            _gunnerQueue.Enqueue(firingNow);
            if (ammo.ShortName == AmmoType.AmmoShortName.Mg) _coaxCooldown = 3f;
            if (_currentTarget != null) round.Destroyed += this.Sensing;
        }

        public void Reloaded(AmmoType.AmmoClip clip)
        {            
            if (_loaderIncap) return;

            int panic = _panicked ? 1 : 0;
            int random = UnityEngine.Random.Range(0, 4);
            AmmoType.AmmoShortName ammoType = clip.MinimalPattern[0].AmmoType.ShortName;
            if (ammoType == AmmoType.AmmoShortName.Sabot) { VoiceLine sabotReady = new VoiceLine(VoiceSet.SabotReady[panic, random], "Sabot ready!", 3f); _loaderQueue.Enqueue(sabotReady); }
            if (ammoType == AmmoType.AmmoShortName.Heat) { VoiceLine heatReady = new VoiceLine(VoiceSet.HeatReady[panic, random], "HEAT ready!", 3f); _loaderQueue.Enqueue(heatReady); }
            if (ammoType == AmmoType.AmmoShortName.He) { VoiceLine heshReady = new VoiceLine(VoiceSet.HeshReady[panic, random], "HESH ready!", 3f); _loaderQueue.Enqueue(heshReady); }
        }

        public void NewTarget(TargetChangedEventArgs eventArgs)
        {
            _traversing = false;
            _steady = false;            
            _commanderQueue.Clear();
            _gunnerQueue.Clear();
            _traverseCooldown = 0f; 

            if (eventArgs.NewTarget.Owner.InfoBroker.Neutralized || eventArgs.NewTarget.Owner.InfoBroker.IsVisiblyOnFire) { MelonLogger.Msg("assigned target already dead?"); return; }
            if (_currentTarget != null)
            {                
                int panic = _panicked ? 1 : 0;
                int random = UnityEngine.Random.Range(0, 4);                
                
                VoiceLine stopNextTarget = new VoiceLine(VoiceSet.StopNextTarget[panic, random], "Stop! Next Target!", 3f);
                if (!_commanderIncap) _commanderQueue.Enqueue(stopNextTarget); 
                else _gunnerQueue.Enqueue(stopNextTarget);                
            }
            
            _queuedTarget = eventArgs.NewTarget;
            if (_queuedTarget == null)
            {
                Utilities.Log("New Target empty?");
                return;
            }
        }

        private void GunnerAnnounceTarget()
        {
            int panic = _panicked ? 1 : 0;
            int random = UnityEngine.Random.Range(0, 4);
            bool trench = false;

            _currentTarget = _queuedTarget;
            _queuedTarget = null;            
            TargetShortNameUs targetShort = _currentTarget.ShortNameUs;
            VoiceLine ammo = new VoiceLine(null, null, 0f);
            VoiceLine sabot = new VoiceLine(VoiceSet.Sabot[panic, random], "Sabot!", 3f);
            VoiceLine heat = new VoiceLine(VoiceSet.Heat[panic, random], "HEAT!", 3f);
            VoiceLine hesh = new VoiceLine(VoiceSet.Hesh[panic, random], "Hesh!", 3f);
            VoiceLine coax = new VoiceLine(VoiceSet.Heat[panic, random], "Coax!", 3f);
            if (targetShort == TargetShortNameUs.Troops)
            {
                InfantryUnit inf = (InfantryUnit)_currentTarget.Owner;
                if (inf.Emplacement != null) trench = true;
            }            

            switch (targetShort)
            {
                case TargetShortNameUs.Tank:
                    _gunnerQueue.Enqueue(new VoiceLine(VoiceSet.ContactTank[panic, random], "Contact, tank!", 3f, 0.1f));
                    if (!CheckSabot()) { ammo = _hasHEAT ? heat : hesh;}
                    else ammo = sabot;
                    break;
                case TargetShortNameUs.Pc:
                    _gunnerQueue.Enqueue(new VoiceLine(VoiceSet.ContactApc[panic, random], "Contact, APC!", 3f, 0.1f));
                    if (!CheckSabot()) { ammo = _hasHEAT ? heat : hesh; }
                    else ammo = sabot;
                    break;
                case TargetShortNameUs.Troops:
                    if (trench) _gunnerQueue.Enqueue(new VoiceLine(VoiceSet.ContactTrench[panic, random], "Contact, trench!", 3f, 0.1f)); 
                    else _gunnerQueue.Enqueue(new VoiceLine(VoiceSet.ContactMen[panic, random], "Contact, men!", 3f, 0.1f));
                    
                    if (broker.DistanceToTarget > 800f) {
                        if (!CheckHE() && CheckSabot()) { ammo = sabot; }
                        else { ammo = _hasHEAT ? heat : hesh; }
                    } 
                    else ammo = coax;
                    break;                
                case TargetShortNameUs.Truck:
                    _gunnerQueue.Enqueue(new VoiceLine(VoiceSet.ContactTransport[panic, random], "Contact, transport!", 3f, 0.1f));
                    if (broker.DistanceToTarget > 1800f && CheckSabot()) ammo = sabot;
                    else if (broker.DistanceToTarget > 800f) { ammo = _hasHEAT ? heat : hesh; }
                    else ammo = coax;
                        break;
                case TargetShortNameUs.Chopper:
                    _gunnerQueue.Enqueue(new VoiceLine(VoiceSet.ContactHeli[panic, random], "Contact, helicopter!", 3f, 0.1f));
                    if (CheckSabot()) ammo = sabot;
                    else if (CheckHE()) ammo = _hasHEAT ? heat : hesh;
                    else ammo = coax;
                    break;
                case TargetShortNameUs.Antitank:
                    _gunnerQueue.Enqueue(new VoiceLine(VoiceSet.ContactAnt[panic, random], "Contact, ant!", 3f, 0.1f));
                    if (CheckSabot() && broker.DistanceToTarget > 1200f)
                        ammo = sabot;
                    else if (CheckHE() && broker.DistanceToTarget > 800f) ammo = _hasHEAT ? heat : hesh;
                    else ammo = coax;
                    break;
            }

            if (_laserLost)
            {
                if (broker.DistanceToTarget < 1200f) _gunnerQueue.Enqueue(new VoiceLine(VoiceSet.Near[panic, random], "Near!", 3f, 0.1f));
                else if (broker.DistanceToTarget < 1700f) _gunnerQueue.Enqueue(new VoiceLine(VoiceSet.Middle[panic, random], "Middle!", 3f, 0.1f));
                else _gunnerQueue.Enqueue(new VoiceLine(VoiceSet.Far[panic, random], "Far!", 3f, 0.1f));
            }
            else
            {
                _gunnerQueue.Enqueue(new VoiceLine(VoiceSet.Range[panic, RangeIndex(broker.DistanceToTarget, out string text)], $"{text}!", 3f));
            }
            _gunnerQueue.Enqueue(ammo);
        }
        private void CommanderAnnounceTarget()
        {
            int panic = _panicked ? 1 : 0;
            int random = UnityEngine.Random.Range(0, 4);

            _currentTarget = _queuedTarget;
            _queuedTarget = null;            
            TargetShortNameUs targetShort = _currentTarget.ShortNameUs;
            if (targetShort == TargetShortNameUs.Troops)
            {
                InfantryUnit inf = (InfantryUnit)_currentTarget.Owner;
                if (inf.Emplacement != null) targetShort = TargetShortNameUs.Bunker;
            }
            
            switch (targetShort)
            {
                case TargetShortNameUs.Tank:
                    if (!CheckSabot())
                    {                        
                        if (_hasHEAT) { VoiceLine heatLaseTank = new VoiceLine(VoiceSet.HeatLaseTank[panic, random], "HEAT, lase, tank!", 3f); _commanderQueue.Enqueue(heatLaseTank); }
                        else { VoiceLine heshLaseTank = new VoiceLine(VoiceSet.HeshLaseTank[panic, random], "HESH, lase, tank!", 3f); _commanderQueue.Enqueue(heshLaseTank); }
                       
                    }
                    else { 
                        random = UnityEngine.Random.Range(0, 5);
                        VoiceLine sabotLaseTank = new VoiceLine(VoiceSet.SabotLaseTank[panic, random], "Sabot, lase, tank!", 3f); 
                        _commanderQueue.Enqueue(sabotLaseTank); }
                    break;

                case TargetShortNameUs.Pc:
                    if (!CheckSabot())
                    {
                        if (_hasHEAT) { VoiceLine heatLaseApc = new VoiceLine(VoiceSet.HeatLaseApc[panic, random], "HEAT, lase, APC!", 3f); _commanderQueue.Enqueue(heatLaseApc); }
                        else { VoiceLine heshLaseApc = new VoiceLine(VoiceSet.HeshLaseApc[panic, random], "HESH, lase, APC!", 3f); _commanderQueue.Enqueue(heshLaseApc); }
                    }
                    else { VoiceLine sabotLaseApc = new VoiceLine(VoiceSet.SabotLaseApc[panic, random], "Sabot, lase, APC!", 3f); _commanderQueue.Enqueue(sabotLaseApc); }                    
                    break;

                case TargetShortNameUs.Troops:
                    if (broker.DistanceToTarget > 800f)
                    {
                        if (!CheckHE() && CheckSabot()) { VoiceLine sabotLaseMen = new VoiceLine(VoiceSet.SabotLaseMen[panic, random], "Sabot, lase, men!", 3f); _commanderQueue.Enqueue(sabotLaseMen); }
                        else if (_hasHEAT) { VoiceLine heatLaseMen = new VoiceLine(VoiceSet.HeatLaseMen[panic, random], "HEAT, lase, men!", 3f); _commanderQueue.Enqueue(heatLaseMen); }
                        else { VoiceLine heshLaseMen = new VoiceLine(VoiceSet.HeshLaseMen[panic, random], "HESH, lase, men!", 3f); _commanderQueue.Enqueue(heshLaseMen); }
                    }
                    else { VoiceLine coaxLaseMen = new VoiceLine(VoiceSet.CoaxLaseMen[panic, random], "Coax, lase, men!", 3f); _commanderQueue.Enqueue(coaxLaseMen); }
                    break;

                case TargetShortNameUs.Bunker:
                    if (broker.DistanceToTarget > 800f)
                    {
                        if (!CheckHE() && CheckSabot()) { VoiceLine sabotLaseTrench = new VoiceLine(VoiceSet.SabotLaseTrench[panic, random], "Sabot, lase, trench!", 3f); _commanderQueue.Enqueue(sabotLaseTrench); }
                        else if (_hasHEAT) { VoiceLine heatLaseTrench = new VoiceLine(VoiceSet.HeatLaseTrench[panic, random], "HEAT, lase, trench!", 3f); _commanderQueue.Enqueue(heatLaseTrench); }
                        else { VoiceLine heshLaseTrench = new VoiceLine(VoiceSet.HeshLaseTrench[panic, random], "HESH, lase, trench!", 3f); _commanderQueue.Enqueue(heshLaseTrench); }
                    }
                    else { VoiceLine coaxLaseTrench = new VoiceLine(VoiceSet.CoaxLaseTrench[panic, random], "Coax, lase, trench!", 3f); _commanderQueue.Enqueue(coaxLaseTrench); }
                    break;

                case TargetShortNameUs.Truck:
                    if (broker.DistanceToTarget > 1800f && CheckSabot()) { 
                        VoiceLine sabotLaseTransport = new VoiceLine(VoiceSet.SabotLaseTransport[panic, random], "Sabot, lase, transport!", 3f); 
                        _commanderQueue.Enqueue(sabotLaseTransport); 
                        break; }
                    if (broker.DistanceToTarget > 800f)
                    {
                        if (_hasHEAT) { VoiceLine heatLaseTransport = new VoiceLine(VoiceSet.HeatLaseTransport[panic, random], "HEAT, lase, transport!", 3f); _commanderQueue.Enqueue(heatLaseTransport); }
                        else { VoiceLine heshLaseTransport = new VoiceLine(VoiceSet.HeshLaseTransport[panic, random], "HESH, lase, transport!", 3f); _commanderQueue.Enqueue(heshLaseTransport); }                       
                    }
                    else { VoiceLine coaxLaseTransport = new VoiceLine(VoiceSet.CoaxLaseTransport[panic, random], "Coax, lase, transport!", 3f); _commanderQueue.Enqueue(coaxLaseTransport); }
                    break;

                case TargetShortNameUs.Chopper:
                    if (CheckSabot()) { VoiceLine sabotLaseHeli = new VoiceLine(VoiceSet.SabotLaseHeli[panic, random], "Sabot, lase, helicopter!", 3f); _commanderQueue.Enqueue(sabotLaseHeli); }
                    else if (CheckHE())
                    {
                        if (_hasHEAT) { VoiceLine heatLaseHeli = new VoiceLine(VoiceSet.HeatLaseHeli[panic, random], "HEAT, lase, helicopter!", 3f); _commanderQueue.Enqueue(heatLaseHeli); }
                        else { VoiceLine heshLaseHeli = new VoiceLine(VoiceSet.HeshLaseHeli[panic, random], "HESH, lase, helicopter!", 3f); _commanderQueue.Enqueue(heshLaseHeli); }
                    }
                    else { VoiceLine coaxLaseHeli = new VoiceLine(VoiceSet.CoaxLaseHeli[panic, random], "Coax, lase, helicopter!", 3f); _commanderQueue.Enqueue(coaxLaseHeli); }                    
                    break;

                case TargetShortNameUs.Antitank:
                    if (CheckSabot() && broker.DistanceToTarget > 1200f) { VoiceLine sabotLaseAnt = new VoiceLine(VoiceSet.SabotLaseAnt[panic, random], "Sabot, lase, ant!", 3f); _commanderQueue.Enqueue(sabotLaseAnt); }
                    else if (CheckHE() && broker.DistanceToTarget > 800f)
                    {
                        if (_hasHEAT) { VoiceLine heatLaseAnt = new VoiceLine(VoiceSet.HeatLaseAnt[panic, random], "HEAT, lase, ant!", 3f); _commanderQueue.Enqueue(heatLaseAnt); }
                        else { VoiceLine heshLaseAnt = new VoiceLine(VoiceSet.HeshLaseAnt[panic, random], "HESH, lase, ant!", 3f); _commanderQueue.Enqueue(heshLaseAnt); }
                    }
                    else { VoiceLine coaxLaseAnt = new VoiceLine(VoiceSet.CoaxLaseAnt[panic, random], "Coax, lase, ant!", 3f); _commanderQueue.Enqueue(coaxLaseAnt); }                    
                    break;
            }
            TraverseSteadyOn();
        }

        private void CommanderDegradedTarget()
        {
            int panic = _panicked ? 1 : 0;
            int random = UnityEngine.Random.Range(0, 4);
            bool trench = false;

            _currentTarget = _queuedTarget;
            _queuedTarget = null;
            TargetShortNameUs targetShort = _currentTarget.ShortNameUs;
            
            string targetTxt = "";
            VoiceLine ammo = new VoiceLine(null, null, 0f);
            VoiceLine target = new VoiceLine(null, null, 0f);
            VoiceLine rangeVox = new VoiceLine(VoiceSet.Range[panic, RangeIndex(broker.DistanceToTarget, out string rangeTxt)], " ", 3f);

            if (targetShort == TargetShortNameUs.Troops)
            {
                InfantryUnit inf = (InfantryUnit)_currentTarget.Owner;
                if (inf.Emplacement != null) { trench = true; }
            }

            switch (targetShort)
            {
                case TargetShortNameUs.Tank:
                    target = new VoiceLine(VoiceSet.Tank[panic, random], " ", 3f);
                    targetTxt = "tank";
                    if (!CheckSabot())
                    {
                        if (_hasHEAT) { ammo = new VoiceLine(VoiceSet.Heat[panic, random], "HEAT", 3f); }
                        else { ammo = new VoiceLine(VoiceSet.Hesh[panic, random], "HESH", 3f); }                        
                    }
                    else
                    {
                        if (broker.DistanceToTarget < 1300f) {
                            VoiceLine sabotBattleTank = new VoiceLine(VoiceSet.SabotBattleTank[panic, random], "Sabot, battle, tank!", 3f);
                            _degradedRange = DegradedRange.Battle;
                            _commanderQueue.Enqueue(sabotBattleTank); 
                            TraverseSteadyOn();
                            return;
                        }
                        else if (broker.DistanceToTarget > 1300f && broker.DistanceToTarget < 1700f) {
                            VoiceLine sabot1500Tank = new VoiceLine(VoiceSet.Sabot1500Tank[panic, random], "Sabot, 1500, tank!", 3f);
                            _degradedRange = DegradedRange.OneFiveHundred;
                            _commanderQueue.Enqueue(sabot1500Tank); 
                            TraverseSteadyOn();
                            return;
                        } 
                        else ammo = new VoiceLine(VoiceSet.Sabot[panic, random], "Sabot", 3f);                            
                        
                    }
                    break;
                case TargetShortNameUs.Pc:
                    target = new VoiceLine(VoiceSet.Apc[panic, random], " ", 3f);
                    targetTxt = "APC";
                    if (!CheckSabot())
                    {
                        if (_hasHEAT) { ammo = new VoiceLine(VoiceSet.Heat[panic, random], "HEAT", 3f); }
                        else { ammo = new VoiceLine(VoiceSet.Hesh[panic, random], "HESH", 3f); }                        
                    } 
                    else
                    {
                        if (broker.DistanceToTarget < 1300f) {
                            VoiceLine sabotBattleApc = new VoiceLine(VoiceSet.SabotBattleApc[panic, random], "Sabot, battle, APC!", 3f);
                            _degradedRange = DegradedRange.Battle;
                            _commanderQueue.Enqueue(sabotBattleApc); 
                            TraverseSteadyOn();
                            return;
                        }
                        else if (broker.DistanceToTarget > 1300f && broker.DistanceToTarget < 1700f) {
                            VoiceLine sabot1500Apc = new VoiceLine(VoiceSet.Sabot1500Apc[panic, random], "Sabot, 1500, APC!", 3f);
                            _degradedRange = DegradedRange.OneFiveHundred;
                            _commanderQueue.Enqueue(sabot1500Apc); 
                            TraverseSteadyOn();
                            return;
                        }
                        else ammo = new VoiceLine(VoiceSet.Sabot[panic, random], "Sabot", 3f);                            
                    }
                    break;
                case TargetShortNameUs.Troops:                
                    target = trench ? (new VoiceLine(VoiceSet.Trench[panic, random], " ", 3f)) : (new VoiceLine(VoiceSet.Men[panic, random], " ", 3f));
                    targetTxt = trench ? "trench" : "men";                    
                    if (broker.DistanceToTarget > 800f) {
                        if (!CheckHE() && CheckSabot())
                        {
                            if (broker.DistanceToTarget < 1300f) {
                                VoiceLine sabotBattleSquish = (trench) ? new VoiceLine(VoiceSet.SabotBattleTrench[panic, random], "Sabot, battle, trench!", 3f) : new VoiceLine(VoiceSet.SabotBattleMen[panic, random], "Sabot, battle, men!", 3f);
                                _degradedRange = DegradedRange.Battle;
                                _commanderQueue.Enqueue(sabotBattleSquish); 
                                TraverseSteadyOn();
                                return;
                            }
                            else if (broker.DistanceToTarget > 1300f && broker.DistanceToTarget < 1700f) {
                                VoiceLine sabot1500Squish = (trench) ? new VoiceLine(VoiceSet.Sabot1500Trench[panic, random], "Sabot, 1500, trench!", 3f): new VoiceLine(VoiceSet.Sabot1500Men[panic, random], "Sabot, 1500, men!", 3f);
                                _degradedRange = DegradedRange.OneFiveHundred;
                                _commanderQueue.Enqueue(sabot1500Squish); 
                                TraverseSteadyOn();
                                return;
                            }
                            else ammo = new VoiceLine(VoiceSet.Sabot[panic, random], "Sabot", 3f);
                        }
                        else
                        {
                            if (_hasHEAT) { ammo = new VoiceLine(VoiceSet.Heat[panic, random], "HEAT", 3f); }
                            else { ammo = new VoiceLine(VoiceSet.Hesh[panic, random], "HESH", 3f); } 
                        }                        
                    } 
                    else 
                    { ammo = new VoiceLine(VoiceSet.Coax[panic, random], "Coax", 3f); }
                    break;
                case TargetShortNameUs.Truck:
                    target = new VoiceLine(VoiceSet.Transport[panic, random], " ", 3f);
                    targetTxt = "transport";
                    if ((broker.DistanceToTarget > 1800f && CheckSabot()) || !CheckHE())
                    {
                        if (broker.DistanceToTarget < 1300f) {
                            VoiceLine sabotBattleTransport = new VoiceLine(VoiceSet.SabotBattleTransport[panic, random], "Sabot, battle, transport!", 3f);
                            _degradedRange = DegradedRange.Battle;
                            _commanderQueue.Enqueue(sabotBattleTransport); 
                            TraverseSteadyOn();
                            return;
                        }
                        else if (broker.DistanceToTarget > 1300f && broker.DistanceToTarget < 1700f) {
                            VoiceLine sabot1500Transport = new VoiceLine(VoiceSet.Sabot1500Transport[panic, random], "Sabot, 1500, transport!", 3f);
                            _degradedRange = DegradedRange.OneFiveHundred;
                            _commanderQueue.Enqueue(sabot1500Transport); 
                            TraverseSteadyOn();
                            return;
                        }
                        else ammo = new VoiceLine(VoiceSet.Sabot[panic, random], "Sabot", 3f);
                        break;
                    }
                    if (broker.DistanceToTarget > 800f)
                    {
                        if (_hasHEAT) { ammo = new VoiceLine(VoiceSet.Heat[panic, random], "HEAT", 3f); }
                        else { ammo = new VoiceLine(VoiceSet.Hesh[panic, random], "HESH", 3f); }
                    }
                    else { ammo = new VoiceLine(VoiceSet.Coax[panic, random], "Coax", 3f); }
                    break;
                case TargetShortNameUs.Chopper:
                    target = new VoiceLine(VoiceSet.Heli[panic, random], " ", 3f);
                    targetTxt = "helicopter";
                    if (CheckSabot()) {
                        if (broker.DistanceToTarget < 1300f) { 
                            VoiceLine sabotBattleHeli = new VoiceLine(VoiceSet.SabotBattleHeli[panic, random], "Sabot, battle, helicopter!", 3f);
                            _degradedRange = DegradedRange.Battle;
                            _commanderQueue.Enqueue(sabotBattleHeli); 
                            TraverseSteadyOn();
                            return;
                        }
                        else if (broker.DistanceToTarget > 1300f && broker.DistanceToTarget < 1700f) { 
                            VoiceLine sabot1500Heli = new VoiceLine(VoiceSet.Sabot1500Heli[panic, random], "Sabot, 1500, helicopter!", 3f);
                            _degradedRange = DegradedRange.OneFiveHundred;
                            _commanderQueue.Enqueue(sabot1500Heli);
                            TraverseSteadyOn();
                            return;
                        }
                        else ammo = new VoiceLine(VoiceSet.Sabot[panic, random], "Sabot", 3f);
                    }
                    else if (CheckHE())
                    {
                        if (_hasHEAT) { ammo = new VoiceLine(VoiceSet.Heat[panic, random], "HEAT", 3f); }
                        else { ammo = new VoiceLine(VoiceSet.Hesh[panic, random], "HESH", 3f); }
                    }
                    else { ammo = new VoiceLine(VoiceSet.Coax[panic, random], "Coax", 3f); }
                    break;
                case TargetShortNameUs.Antitank:
                    target = new VoiceLine(VoiceSet.Ant[panic, random], " ", 3f);
                    targetTxt = "ant";
                    if (CheckSabot() && broker.DistanceToTarget > 1200f)
                    {
                        if (broker.DistanceToTarget < 1300f) { 
                            VoiceLine sabotBattleAnt = new VoiceLine(VoiceSet.SabotBattleAnt[panic, random], "Sabot, battle, ant!", 3f);
                            _degradedRange = DegradedRange.Battle;
                            _commanderQueue.Enqueue(sabotBattleAnt); 
                            TraverseSteadyOn();
                            return;
                        }
                        else if (broker.DistanceToTarget > 1300f && broker.DistanceToTarget < 1700f) { 
                            VoiceLine sabot1500Ant = new VoiceLine(VoiceSet.Sabot1500Ant[panic, random], "Sabot, 1500, ant!", 3f);
                            _degradedRange = DegradedRange.OneFiveHundred;
                            _commanderQueue.Enqueue(sabot1500Ant); 
                            TraverseSteadyOn();
                            return;
                        }
                        else ammo = new VoiceLine(VoiceSet.Sabot[panic, random], "Sabot", 3f);
                    }
                    else if (CheckHE() && broker.DistanceToTarget > 800f)
                    {
                        if (_hasHEAT) { ammo = new VoiceLine(VoiceSet.Heat[panic, random], "HEAT", 3f); }
                        else { ammo = new VoiceLine(VoiceSet.HeshLaseAnt[panic, random], "HESH", 3f); }
                    }
                    else { ammo = new VoiceLine(VoiceSet.Coax[panic, random], "Coax", 3f); }
                    break;
            }
            ammo.subtitle += $", {rangeTxt}, {targetTxt}!"; 
            _commanderQueue.Enqueue(ammo);
            _commanderQueue.Enqueue(rangeVox);
            _commanderQueue.Enqueue(target);
            _degradedRange = DegradedRange.Estimated;
            TraverseSteadyOn();
        }

        private bool CheckSabot()
        {
            GHPC.Weapons.AmmoRack readyRack = broker.FirstWeaponInfo.Weapon.Feed.ReadyRack;
            int sabotCount = 0;
            foreach (AmmoType.AmmoClip clip in readyRack.StoredClips)
            {
                if (clip.MinimalPattern[0].AmmoType.ShortName == AmmoType.AmmoShortName.Sabot) sabotCount++;
            }

            if (sabotCount > 0) return true;
            AmmoType typeInBreech = broker.FirstWeaponInfo.Weapon.Feed.AmmoTypeInBreech;
            if (typeInBreech?.ShortName == AmmoType.AmmoShortName.Sabot && broker.FirstWeaponInfo.Weapon.CurrentClipRemainingCount == 1) return true;
            else return false;
        }

        private bool CheckHE()
        {
            GHPC.Weapons.AmmoRack readyRack = broker.FirstWeaponInfo.Weapon.Feed.ReadyRack;
            int heCount = 0;
            foreach (AmmoType.AmmoClip clip in readyRack.StoredClips)
            {
                if (clip.MinimalPattern[0].AmmoType.ShortName == AmmoType.AmmoShortName.Heat ||
                    clip.MinimalPattern[0].AmmoType.ShortName == AmmoType.AmmoShortName.He) heCount++;
            }

            if (heCount > 0) return true;
            AmmoType typeInBreech = broker.FirstWeaponInfo.Weapon.Feed.AmmoTypeInBreech;
            if ((typeInBreech?.ShortName == AmmoType.AmmoShortName.Heat || typeInBreech?.ShortName == AmmoType.AmmoShortName.He)
                && broker.FirstWeaponInfo.Weapon.CurrentClipRemainingCount == 1) return true;
            else return false;
        }

        private void TraverseSteadyOn()
        {            
            int panic = _panicked ? 1 : 0;
            int random = UnityEngine.Random.Range(0, 4);            

            if (Mathf.Abs(broker.AzimuthAngleToTarget) < Mathf.Atan(3.5f / broker.DistanceToTarget) * 57.29578f)
            {
                _gunnerCooldown = (!_traversing && !_steady) ? 2.1f : _gunnerCooldown = 1.3f; 
                _traversing = false;
                _steady = false;                
                _commanderCooldown = 0f;                
                _commanderQueue.Enqueue(new VoiceLine(VoiceSet.On[panic, random], "On!", 3f, 2.3f));                
                
                int newRandom = (random < 3) ? (random + 1) : 0;
                if (_laserLost) {
                    switch (_degradedRange)
                    {
                        case DegradedRange.Battle:
                            _gunnerQueue.Enqueue(new VoiceLine(VoiceSet.Battle[panic, random], " ", 0f, 0.1f));
                            _gunnerQueue.Enqueue(new VoiceLine(VoiceSet.On[panic, newRandom], "Battle - On!", 3f));
                            break;
                        case DegradedRange.OneFiveHundred:
                            _gunnerQueue.Enqueue(new VoiceLine(VoiceSet.Range[panic, 11], " ", 0f, 0.1f));
                            _gunnerQueue.Enqueue(new VoiceLine(VoiceSet.On[panic, newRandom], "1500 - On!", 3f));
                            break;
                        case DegradedRange.Estimated:
                            _gunnerQueue.Enqueue(new VoiceLine(VoiceSet.Range[panic, RangeIndex(broker.DistanceToTarget, out string text)], (" "), 3f));
                            _gunnerQueue.Enqueue(new VoiceLine(VoiceSet.On[panic, newRandom], $"{text} - On!", 3f));
                            break;
                    }
                }
                else
                {                    
                    VoiceLine newOn = new VoiceLine(VoiceSet.On[panic, newRandom], " ", 0f, 0.1f);
                    _gunnerQueue.Enqueue(newOn);
                    _gunnerQueue.Enqueue(new VoiceLine(VoiceSet.Range[panic, RangeIndex(broker.DistanceToTarget, out string text)], ($"On - {text} !"), 3f));
                }

                string fireTxt = "Fire!";
                if (_panicked) { if (random == 3) fireTxt = "Kill him!"; else if (random == 2) fireTxt = "Fire-fire!"; }
                
                _commanderQueue.Enqueue(new VoiceLine(VoiceSet.Fire[panic, random], fireTxt, 3f, 2f));                
                return;
            }

            if ((Mathf.Abs(broker.AzimuthAngleToTarget) / broker.GunSightFieldOfView < 0.5f) && !_steady)
            {
                if (!_traversing)
                {
                    if (broker.AzimuthAngleToTarget >= 0f)
                    {
                        VoiceLine steadyRight = new VoiceLine(VoiceSet.SteadyRight[panic, random], "Steady right!", 3f);
                        _commanderQueue.Enqueue(steadyRight);
                    }
                    else {
                        VoiceLine steadyLeft = new VoiceLine(VoiceSet.SteadyLeft[panic, random], "Steady left!", 3f);
                        _commanderQueue.Enqueue(steadyLeft);
                    }
                    
                }
                else { VoiceLine steady = new VoiceLine(VoiceSet.Steady[panic, random], "Steady!", 3f); _commanderQueue.Enqueue(steady); }
                _steady = true;
                _traverseCooldown = 1.5f;
            }

            if (!_traversing && !_steady)
            {
                if (broker.AzimuthAngleToTarget >= 0f) { VoiceLine traverseRight = new VoiceLine(VoiceSet.TraverseRight[panic, random], "Traverse right!", 3f); _commanderQueue.Enqueue(traverseRight); }
                else { VoiceLine traverseLeft = new VoiceLine(VoiceSet.TraverseLeft[panic, random], "Traverse left!", 3f); _commanderQueue.Enqueue(traverseLeft); }                
                _traversing = true;
                _traverseCooldown = 1.5f;
            }
        }

        private void Sensing(LiveRound round, Vector3 worldPos)
        {
            round.Destroyed -= this.Sensing;
            if (round.Info.ShortName == AmmoType.AmmoShortName.Coax && _coaxCooldown > 0f) return;

            int panic = _panicked ? 1 : 0;
            int random = UnityEngine.Random.Range(0, 4);

            VoiceLine hit = new VoiceLine(VoiceSet.Target[panic, random], "Target!", 3f);
            VoiceLine fallenShort = new VoiceLine(VoiceSet.Add[panic, random], "Add!", 3f);
            VoiceLine fallenOver = new VoiceLine(VoiceSet.Drop[panic, random], "Drop!", 3f);
            VoiceLine doubtfulLeft = new VoiceLine(VoiceSet.Right[panic, random], "Right!", 3f);
            VoiceLine doubtfulRight = new VoiceLine(VoiceSet.Left[panic, random], "Left!", 3f);
            
            Vector3 impact = worldPos;            
            Vector3 shooterPos = broker.Unit.RootTransform.position;
            Vector3 dirFromImpact = impact - shooterPos;
            Vector3 targetPos = broker.CurrentTarget.RootTransform.position;
            Vector3 dirFromTarget = targetPos - shooterPos;
            float dirImpactDistance = dirFromImpact.magnitude;
            float dirTargetDistance = dirFromTarget.magnitude;
            float deltaDistances = dirImpactDistance - dirTargetDistance;
            float impactToTargetDistance = (impact - targetPos).magnitude;
            IUnit hitUnit = null;

            if (round != null && round.ShotInfo.HitUnits != null && round.ShotInfo.HitUnits.Count > 0)
            {
                hitUnit = round.ShotInfo.HitUnits[0];
                if (hitUnit != null && !hitUnit.InfoBroker.IsVisiblyOnFire && !hitUnit.InfoBroker.Neutralized)
                {
                    _currentTarget = (GHPC.AI.Interfaces.ITarget)hitUnit;
                    broker.ForceSetTarget(_currentTarget);
                    _steady = false;
                    _traversing = false;                    
                }

                //_steady = false;                
                //_traversing = false;                
                if (_gunnerQueue.Count > 0) { foreach (var voice in _gunnerQueue.ToArray()) { if (voice.subtitle == "Target!") return; MelonLogger.Msg("'target' line triggered more than once"); } }
                _gunnerQueue.Clear();
                _gunnerCooldown = 0f;                
                _gunnerQueue.Enqueue(hit);
                return;
                
            }
            else
            {                
                if (deltaDistances <= -100f) { _gunnerQueue.Enqueue(fallenShort); return; }
                if (deltaDistances >= 500f) { _gunnerQueue.Enqueue(fallenOver); return; }

                dirFromImpact.y = 0f;
                dirFromTarget.y = 0f;
                float angleImpactTarget = Vector3.Angle(dirFromImpact, dirFromTarget);
                if (angleImpactTarget > 12f)
                {
                    MelonLogger.Msg("uhhh what?");
                }
                float degreesClamp = Mathf.Atan(3f / dirTargetDistance) * 57.29578f;
                if (angleImpactTarget < degreesClamp)
                {
                    if (deltaDistances < -5f) { _gunnerQueue.Enqueue(fallenShort); return; }
                    if (deltaDistances > 5f) { _gunnerQueue.Enqueue(fallenOver); return; }
                }
                if (Vector3.Dot(dirFromImpact.normalized, Vector3.Cross(dirFromTarget, Vector3.down).normalized) < 0f)
                {
                    _gunnerQueue.Enqueue(doubtfulLeft); return;
                }
                else
                {
                    _gunnerQueue.Enqueue(doubtfulRight); return;
                }
            }
        }

        private void FinalTargetDestroyed()
        {  
            if (unitAI._targetSensor._activeTargets.Count == 0)
            {
                int panic = _panicked ? 1 : 0;
                _commanderCooldown = 0.5f;
                int random = UnityEngine.Random.Range(0, 4);
                VoiceLine targetStop = new VoiceLine(VoiceSet.TargetStop[panic, random], "Target stop!", 3f);
                if (_commanderIncap) 
                {
                    _gunnerCooldown = 0.5f;
                    _gunnerQueue.Enqueue(targetStop); 
                }
                else
                {
                    _commanderCooldown = 0.5f;
                    _commanderQueue.Enqueue(targetStop);
                    _gunnerCooldown = 4f;
                }
                
                VoiceLine startMode = (_gpsCam.Damaged) ? new VoiceLine(VoiceSet.Apds1000MainStartmode[panic, random], "APDS, 1000, main, start mode", 3.5f) 
                    : new VoiceLine(VoiceSet.BattleMainStartmode[panic, random], "Battle, main, start mode", 3f);
                _gunnerQueue.Enqueue(startMode);
                _currentTarget = null;
            }            
            _traversing = false;
            _steady = false;            
        }

        private void CrewmanWounded(GHPC.Crew.CrewPosition position)
        {
            if (_exclamationCooldown > 0f) return;
            if (playerInput._unitAI != unitAI) return;
            int random = UnityEngine.Random.Range(0, 8);
            loaderVox.Stop();
            loaderVox.clip = VoiceSet.Pain[random];
            loaderVox.Play();
            subtitler.AppendMessage(VoiceSet.PainSubs[random], 3f);
            _exclamationCooldown = 0.5f;
        }

        private void CrewmanIncapacitated(GHPC.Crew.CrewPosition position)
        {            
            if (playerInput._unitAI != unitAI) return;
            switch (position)
            {
                case GHPC.Crew.CrewPosition.Commander:
                    _commanderIncap = true;
                    _commanderQueue.Clear();
                    commanderVox.Stop();
                    break;
                case GHPC.Crew.CrewPosition.Loader:
                    _loaderIncap = true;
                    _loaderQueue.Clear();
                    loaderVox.Stop();
                    break;
                case GHPC.Crew.CrewPosition.Gunner:
                    break;
                case GHPC.Crew.CrewPosition.Driver:
                    break;                    
            }
            if (_exclamationCooldown > 0f) return;
            int random = UnityEngine.Random.Range(0, 8);
            loaderVox.Stop();
            loaderVox.clip = VoiceSet.Pain[random];
            loaderVox.Play();
            subtitler.AppendMessage(VoiceSet.PainSubs[random], 3f);
            if (random % 2 == 0)
            {
                int newRandom = UnityEngine.Random.Range(0, 10);
                gunnerVox.Stop();
                gunnerVox.clip = VoiceSet.Shock[newRandom];
                gunnerVox.Play();                
                subtitler.AppendMessage(VoiceSet.ShockSubs[newRandom]);                
            }
            _exclamationCooldown = 0.5f;
        }

        private void DangerousThreat()
        {
            int random = UnityEngine.Random.Range(0, 3);
            VoiceLine lookingAtUs = new VoiceLine(VoiceSet.LookingAtUs[random], "They're looking at us!", 3f);
            if (!_loaderIncap) _loaderQueue.Enqueue(lookingAtUs); 
            else _commanderQueue.Enqueue(lookingAtUs);
        }

        private void CompartmentPenetrated(AmmoType ammo)
        {
            if (_exclamationCooldown > 0f) return;
            if (playerInput._unitAI != unitAI) return;
            int random = UnityEngine.Random.Range(0, 10);
            loaderVox.Stop();
            loaderVox.clip = VoiceSet.Shock[random];
            loaderVox.Play();            
            subtitler.AppendMessage(VoiceSet.ShockSubs[random]);
            if (random % 2 == 0)
            {
                int newRandom = UnityEngine.Random.Range(0, 8);
                gunnerVox.Stop();
                gunnerVox.clip = VoiceSet.Pain[newRandom];
                gunnerVox.Play();
                subtitler.AppendMessage(VoiceSet.PainSubs[random], 3f);
            }
            _exclamationCooldown = 0.5f;
        }

        private void Evacuation(bool fire)
        {
            if (playerInput._unitAI != unitAI) return;
            int random;
            if (!fire) { 
                int[] nonFireClips = { 0, 1, 3 };
                int temp = UnityEngine.Random.Range(0, nonFireClips.Length);
                random = nonFireClips[temp]; } 
            else { random = UnityEngine.Random.Range(0, 8); }
            
            commanderVox.Stop();
            commanderVox.clip = VoiceSet.Evac[random];
            commanderVox.Play();
            subtitler.AppendMessage(VoiceSet.EvacSubs[random], 3f);
        }

        private int RangeIndex(float rawDistance, out string text)
        {
            int index = ((int)Math.Round(rawDistance / 100f, 0));
            text = index.ToString() + "00";
            index -= 4;
            if (index < 0) { index = 0; text = "400"; }           
            return index;
        }

        private void SetVolume(float newVolume)
        {
            newVolume /= 100;
            commanderVox.volume = newVolume;
            gunnerVox.volume = newVolume;
            loaderVox.volume = newVolume;            
        }

        private void UnregisterEvents() 
        {
            broker.WeaponFired -= this.Firing;
            broker.AnnounceReloadSameClip -= this.Reloaded;
            broker.AnnounceReloadChangedClip -= this.Reloaded;
            broker.CurrentTargetChanged -= this.NewTarget;
            broker.DangerousThreatDetected -= this.DangerousThreat;
            broker.CrewMemberWounded -= this.CrewmanWounded;
            broker.CrewMemberIncapacitated -= this.CrewmanIncapacitated;
            broker.CrewCompartmentPenetrated -= this.CompartmentPenetrated;
            broker.EvacuationCalled -= this.Evacuation;
            CanadianLeopardsClass.gameManager.GetComponent<GHPC.Audio.AudioSettingsManager>().CrewVolumeChanged -= this.SetVolume;
        }
    }    
}
