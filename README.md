# 🔧 RepairVR (for GTAVXR)

**RepairVR** brings hands-on vehicle maintenance to **Grand Theft Auto V** in VR, designed specifically for **GTAVXR**.

Step out of your ride with a Wrench or Hammer, pop the hood, and hold your repair button to restore damaged engines—even vehicles whose engines have burned out to 0% health.

## ✨ Features

- **Tool & Hood Immersion:** Requires a **Wrench** or **Hammer** equipped in hand while standing close to the open hood (or next to the frame on motorcycles and bicycles).
- **Damage-Scaled Repair Time:** Minor dents take around 2.5 seconds, while a wrecked engine at 0% takes 10 seconds of continuous work.
- **Burned-Out Engine Recovery:** Tracks your recently driven vehicle so you can revive engines stalled at 0% health back into drivable condition.
- **Unobtrusive VR Prompts:** Shows live color-coded condition percentages in GTA V's native top-left help box, paired with metallic tool sound cues.
- **Automatic Language Detection:** Matches your GTA V language automatically (`AUTO`), with manual override for English (`EN`) or Spanish (`ES`).

## 🛠 Installation (via GTAVXR Suite)

1. Download `RepairVR_v1.0.0.zip` from the **Releases** tab (containing `scripts\RepairVR.dll` and `scripts\RepairVR.ini`).
2. Open **GTAVXR Suite** and navigate to the **Mods** tab.
3. Import the `.zip` archive directly through the launcher.
4. *(Optional)* Adjust repair duration, tool requirements, language, or controls inside `GTA V\scripts\RepairVR.ini`.

## 🎮 Default Controls

- **Quest 3 (GTAVXR):** Hold **A** (right controller) or **X** (left controller) near the open engine bay (`Control IDs: 21 / 22`).
- **Xbox / PlayStation:** Hold **A / Cross** (`22`) or **Sprint** (`21`) while facing the engine with a tool equipped.

## ⚙ Configuration (`RepairVR.ini`)

- `[General]`: Set `Language` to `AUTO`, `EN`, or `ES`.
- `[Controls]`: Change `RepairHoldControl1` and `RepairHoldControl2` using standard GTA V control IDs.
- `[Settings]`: Tune `MaxDistance`, `MinBonnetAngle`, `FullRepairSeconds`, `MinRepairSeconds`, `EnableSound`, and `RequireTool`.

## 💻 Building from Source

1. Reference `ScriptHookVDotNet3.dll`.
2. Compile `RepairVR.cs` as an **x64 Class Library (`.dll`)** targeting **.NET Framework 4.8**.
3. Place `RepairVR.dll` and `RepairVR.ini` inside your `GTA V\scripts\` directory.

## 📄 License

Open-source release. Feel free to use, adapt, or bundle in your VR setups with credit.
