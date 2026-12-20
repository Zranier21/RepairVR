using System;
using System.Globalization;
using System.IO;
using GTA;
using GTA.Math;
using GTA.Native;

public class RepairVR : Script
{
    private string languageMode = "AUTO";
    private int repairControl1 = 21;
    private int repairControl2 = 22;
    private float maxDistance = 2.2f;
    private float minBonnetAngle = 0.15f;
    private float fullRepairSeconds = 10.0f;
    private float minRepairSeconds = 2.5f;
    private bool enableSound = true;
    private bool requireTool = true;

    private const int HASH_WRENCH = 0x19044EE0;
    private const int HASH_HAMMER = 0x4E875F73;

    private int lastDrivenVeh = 0;
    private int activeVeh = 0;
    private float repairProgress = 0.0f;
    private float repairDuration = 0.0f;
    private DateTime lastTickTime = DateTime.MinValue;
    private DateTime nextSoundTime = DateTime.MinValue;
    private string helpBannerText = null;
    private DateTime helpBannerUntil = DateTime.MinValue;

    public RepairVR()
    {
        LoadConfig();
        Interval = 40;
        Tick += OnTick;
    }

    private void LoadConfig()
    {
        try
        {
            string iniPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, @"scripts\RepairVR.ini");
            if (!File.Exists(iniPath))
                iniPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "RepairVR.ini");
            if (!File.Exists(iniPath)) return;

            string[] lines = File.ReadAllLines(iniPath);
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                if (line.Length == 0 || line.StartsWith(";") || line.StartsWith("[")) continue;
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;

                string key = line.Substring(0, eq).Trim();
                string val = line.Substring(eq + 1).Trim();

                if (key.Equals("Language", StringComparison.OrdinalIgnoreCase))
                    languageMode = val.ToUpperInvariant();
                else if (key.Equals("RepairHoldControl1", StringComparison.OrdinalIgnoreCase))
                    int.TryParse(val, out repairControl1);
                else if (key.Equals("RepairHoldControl2", StringComparison.OrdinalIgnoreCase))
                    int.TryParse(val, out repairControl2);
                else if (key.Equals("MaxDistance", StringComparison.OrdinalIgnoreCase))
                    float.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out maxDistance);
                else if (key.Equals("MinBonnetAngle", StringComparison.OrdinalIgnoreCase))
                    float.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out minBonnetAngle);
                else if (key.Equals("FullRepairSeconds", StringComparison.OrdinalIgnoreCase))
                    float.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out fullRepairSeconds);
                else if (key.Equals("MinRepairSeconds", StringComparison.OrdinalIgnoreCase))
                    float.TryParse(val, NumberStyles.Float, CultureInfo.InvariantCulture, out minRepairSeconds);
                else if (key.Equals("EnableSound", StringComparison.OrdinalIgnoreCase))
                    enableSound = val.Equals("true", StringComparison.OrdinalIgnoreCase) || val == "1";
                else if (key.Equals("RequireTool", StringComparison.OrdinalIgnoreCase))
                    requireTool = val.Equals("true", StringComparison.OrdinalIgnoreCase) || val == "1";
            }
        }
        catch { }
    }
    private bool IsSpanishActive()
    {
        if (languageMode == "ES") return true;
        if (languageMode == "EN") return false;
        int gameLang = Function.Call<int>((Hash)0x2BDD44CC428A7EAE); // GET_CURRENT_LANGUAGE
        return gameLang == 5 || gameLang == 11;
    }

    private void OnTick(object sender, EventArgs e)
    {
        DateTime now = DateTime.UtcNow;
        float dt = (lastTickTime == DateTime.MinValue) ? 0.04f : (float)(now - lastTickTime).TotalSeconds;
        lastTickTime = now;
        if (dt > 0.25f) dt = 0.04f;

        if (Game.IsLoading)
        {
            ResetRepair();
            return;
        }

        if (helpBannerText != null && now < helpBannerUntil)
        {
            ShowHelpThisFrame(helpBannerText);
        }

        int playerPed = Function.Call<int>(Hash.PLAYER_PED_ID);
        if (playerPed <= 0 || !Function.Call<bool>(Hash.DOES_ENTITY_EXIST, playerPed)) return;

        if (Function.Call<bool>(Hash.IS_ENTITY_DEAD, playerPed, false))
        {
            ResetRepair();
            return;
        }

        if (Function.Call<bool>(Hash.IS_PED_IN_ANY_VEHICLE, playerPed, false))
        {
            int currentVeh = Function.Call<int>(Hash.GET_VEHICLE_PED_IS_IN, playerPed, false);
            if (currentVeh > 0 && Function.Call<bool>(Hash.DOES_ENTITY_EXIST, currentVeh))
                lastDrivenVeh = currentVeh;
            ResetRepair();
            return;
        }

        if (requireTool && !HasRepairToolEquipped(playerPed))
        {
            ResetRepair();
            return;
        }

        Vector3 playerPos = Function.Call<Vector3>(Hash.GET_ENTITY_COORDS, playerPed, true);
        int veh = FindRepairableVehicle(playerPos);
        if (veh <= 0 || !Function.Call<bool>(Hash.DOES_ENTITY_EXIST, veh))
        {
            ResetRepair();
            return;
        }

        float healthPct = GetVehicleIntegrityPercent(veh);
        if (healthPct >= 99.5f)
        {
            ResetRepair();
            return;
        }

        if (!CanRepairAtCurrentPosition(veh, playerPos))
        {
            ResetRepair();
            return;
        }

        Function.Call(Hash.DISABLE_CONTROL_ACTION, 0, repairControl1, true);
        Function.Call(Hash.DISABLE_CONTROL_ACTION, 0, repairControl2, true);
        Function.Call(Hash.DISABLE_CONTROL_ACTION, 0, 21, true);
        Function.Call(Hash.DISABLE_CONTROL_ACTION, 0, 22, true);
        Function.Call(Hash.DISABLE_CONTROL_ACTION, 0, 23, true);

        bool isHolding = Function.Call<bool>(Hash.IS_DISABLED_CONTROL_PRESSED, 0, repairControl1) ||
                         Function.Call<bool>(Hash.IS_CONTROL_PRESSED, 0, repairControl1) ||
                         Function.Call<bool>(Hash.IS_DISABLED_CONTROL_PRESSED, 0, repairControl2) ||
                         Function.Call<bool>(Hash.IS_CONTROL_PRESSED, 0, repairControl2);

        if (!isHolding)
        {
            if (activeVeh != 0) ResetRepair();
            string col = GetHealthColorTag(healthPct);
            string msg = IsSpanishActive()
                ? "Estado del vehiculo: " + col + ((int)healthPct).ToString() + "%~w~ | Manten ~INPUT_SPRINT~ para reparar."
                : "Vehicle condition: " + col + ((int)healthPct).ToString() + "%~w~ | Hold ~INPUT_SPRINT~ to repair.";
            ShowHelpThisFrame(msg);
            return;
        }

        ProcessRepairStep(veh, healthPct, dt, now);
    }

    private bool HasRepairToolEquipped(int ped)
    {
        int weaponHash = 0;
        OutputArgument outWeapon = new OutputArgument();
        if (Function.Call<bool>(Hash.GET_CURRENT_PED_WEAPON, ped, outWeapon, true))
        {
            weaponHash = outWeapon.GetResult<int>();
        }
        return weaponHash == HASH_WRENCH || weaponHash == HASH_HAMMER;
    }

    private int FindRepairableVehicle(Vector3 pos)
    {
        if (lastDrivenVeh > 0 && Function.Call<bool>(Hash.DOES_ENTITY_EXIST, lastDrivenVeh))
        {
            if (!Function.Call<bool>(Hash.IS_ENTITY_ON_FIRE, lastDrivenVeh))
            {
                Vector3 lastPos = Function.Call<Vector3>(Hash.GET_ENTITY_COORDS, lastDrivenVeh, true);
                if (pos.DistanceTo(lastPos) <= 6.5f)
                    return lastDrivenVeh;
            }
        }

        int closest = Function.Call<int>(Hash.GET_CLOSEST_VEHICLE, pos.X, pos.Y, pos.Z, 5.5f, 0, 71);
        if (closest > 0 && Function.Call<bool>(Hash.DOES_ENTITY_EXIST, closest) && !Function.Call<bool>(Hash.IS_ENTITY_ON_FIRE, closest))
            return closest;

        int sphereVeh = Function.Call<int>(Hash.GET_RANDOM_VEHICLE_IN_SPHERE, pos.X, pos.Y, pos.Z, 5.5f, 0, 71);
        if (sphereVeh > 0 && Function.Call<bool>(Hash.DOES_ENTITY_EXIST, sphereVeh) && !Function.Call<bool>(Hash.IS_ENTITY_ON_FIRE, sphereVeh))
            return sphereVeh;

        return 0;
    }
    private bool CanRepairAtCurrentPosition(int veh, Vector3 playerPos)
    {
        int modelHash = Function.Call<int>(Hash.GET_ENTITY_MODEL, veh);
        bool isTwoWheeler = Function.Call<bool>(Hash.IS_THIS_MODEL_A_BIKE, modelHash) ||
                            Function.Call<bool>(Hash.IS_THIS_MODEL_A_BICYCLE, modelHash);

        Vector3 vehPos = Function.Call<Vector3>(Hash.GET_ENTITY_COORDS, veh, true);
        if (isTwoWheeler)
        {
            return playerPos.DistanceTo(vehPos) <= maxDistance;
        }

        int bonnetBone = Function.Call<int>(Hash.GET_ENTITY_BONE_INDEX_BY_NAME, veh, "bonnet");
        int engineBone = Function.Call<int>(Hash.GET_ENTITY_BONE_INDEX_BY_NAME, veh, "engine");

        if (bonnetBone != -1)
        {
            float doorAngle = Function.Call<float>(Hash.GET_VEHICLE_DOOR_ANGLE_RATIO, veh, 4);
            if (doorAngle < minBonnetAngle)
                return false;
        }

        Vector3 targetPos = vehPos;
        if (engineBone != -1)
            targetPos = Function.Call<Vector3>(Hash.GET_WORLD_POSITION_OF_ENTITY_BONE, veh, engineBone);
        else if (bonnetBone != -1)
            targetPos = Function.Call<Vector3>(Hash.GET_WORLD_POSITION_OF_ENTITY_BONE, veh, bonnetBone);

        return playerPos.DistanceTo(targetPos) <= maxDistance;
    }

    private float GetVehicleIntegrityPercent(int veh)
    {
        float eng = Function.Call<float>(Hash.GET_VEHICLE_ENGINE_HEALTH, veh);
        float body = Function.Call<float>(Hash.GET_VEHICLE_BODY_HEALTH, veh);

        if (eng <= 0.0f) return 0.0f;

        float engNorm = Math.Max(0.0f, Math.Min(1000.0f, eng)) / 1000.0f;
        float bodyNorm = Math.Max(0.0f, Math.Min(1000.0f, body)) / 1000.0f;
        return ((engNorm * 0.7f) + (bodyNorm * 0.3f)) * 100.0f;
    }

    private void ProcessRepairStep(int veh, float healthPct, float dt, DateTime now)
    {
        Function.Call(Hash.DISABLE_CONTROL_ACTION, 0, 24, true);
        Function.Call(Hash.DISABLE_CONTROL_ACTION, 0, 140, true);
        Function.Call(Hash.DISABLE_CONTROL_ACTION, 0, 141, true);
        Function.Call(Hash.DISABLE_CONTROL_ACTION, 0, 142, true);

        if (activeVeh != veh)
        {
            activeVeh = veh;
            repairProgress = 0.0f;
            float missingRatio = (100.0f - healthPct) / 100.0f;
            repairDuration = Math.Max(minRepairSeconds, fullRepairSeconds * missingRatio);
            nextSoundTime = now;
        }

        repairProgress += dt;
        float ratio = Math.Min(1.0f, repairProgress / repairDuration);
        float visualPct = healthPct + (100.0f - healthPct) * ratio;

        if (enableSound && now >= nextSoundTime)
        {
            nextSoundTime = now.AddMilliseconds(700);
            Function.Call(Hash.PLAY_SOUND_FROM_ENTITY, -1, "Drill_Pin_Break", veh, "DLC_HEIST_FLEECA_SOUNDSET", false, 0);
        }

        string col = GetHealthColorTag(visualPct);
        bool es = IsSpanishActive();
        string progressMsg = es
            ? "Reparando vehiculo... " + col + ((int)visualPct).ToString() + "%~w~."
            : "Repairing vehicle... " + col + ((int)visualPct).ToString() + "%~w~.";
        ShowHelpThisFrame(progressMsg);

        if (ratio >= 1.0f)
        {
            bool wasBonnetOpen = Function.Call<float>(Hash.GET_VEHICLE_DOOR_ANGLE_RATIO, veh, 4) >= minBonnetAngle;
            Function.Call(Hash.SET_VEHICLE_FIXED, veh);
            Function.Call(Hash.SET_VEHICLE_UNDRIVEABLE, veh, false);
            Function.Call(Hash.SET_VEHICLE_ENGINE_HEALTH, veh, 1000.0f);
            Function.Call(Hash.SET_VEHICLE_BODY_HEALTH, veh, 1000.0f);
            Function.Call(Hash.SET_VEHICLE_PETROL_TANK_HEALTH, veh, 1000.0f);
            Function.Call(Hash.SET_VEHICLE_DIRT_LEVEL, veh, 0.0f);

            if (wasBonnetOpen)
            {
                Function.Call(Hash.SET_VEHICLE_DOOR_OPEN, veh, 4, false, true);
            }

            if (enableSound)
            {
                Function.Call(Hash.PLAY_SOUND_FRONTEND, -1, "CHECKPOINT_NORMAL", "HUD_MINI_GAME_SOUNDSET", false);
            }

            helpBannerText = es
                ? "Vehiculo reparado (~g~100%~w~)."
                : "Vehicle repaired (~g~100%~w~).";
            helpBannerUntil = now.AddSeconds(2.5);
            ResetRepair();
        }
    }

    private void ShowHelpThisFrame(string text)
    {
        Function.Call(Hash.BEGIN_TEXT_COMMAND_DISPLAY_HELP, "STRING");
        Function.Call(Hash.ADD_TEXT_COMPONENT_SUBSTRING_PLAYER_NAME, text);
        Function.Call(Hash.END_TEXT_COMMAND_DISPLAY_HELP, 0, false, false, -1);
    }

    private string GetHealthColorTag(float pct)
    {
        if (pct >= 51.0f) return "~g~";
        if (pct >= 21.0f) return "~o~";
        return "~r~";
    }

    private void ResetRepair()
    {
        activeVeh = 0;
        repairProgress = 0.0f;
        repairDuration = 0.0f;
    }
}
