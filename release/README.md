# Wind Angle Autopilot

Autopilot for Sailwind that maintains a target wind angle using PID control. Perfect for long-distance sailing while maintaining optimal boat speed.

## Features

- **Wind Angle Hold**: Automatically steers to maintain a specific wind angle
- **PID Control**: Smooth, responsive steering with configurable gains
- **Auto-Tack/Jibe**: Automatically switch to opposite tack with one button
- **SailInfo Integration**: Uses apparent wind angle if SailInfo mod is installed
- **Configurable Controls**: All keybinds can be customized in config file

## Controls

- **P**: Toggle autopilot ON/OFF (captures current wind angle when activated)
- **K**: Turn left (port) - decrease wind angle by 5°
- **L**: Turn right (starboard) - increase wind angle by 5°
- **; (Semicolon)**: Auto-tack or auto-jibe to opposite side
  - If close-hauled (< 90°): Tacks through the wind
  - If reaching/running (≥ 90°): Jibes around the stern

## Installation

1. Install [BepInEx 5](https://github.com/BepInEx/BepInEx/releases) for Sailwind
2. Install [SailwindModdingHelper](https://thunderstore.io/c/sailwind/p/App24/SailwindModdingHelper/)
3. Optional: Install [SailInfo](https://thunderstore.io/c/sailwind/p/Pr0SkyNesis/SailInfo/) for apparent wind angle
4. Extract this mod to `BepInEx/plugins/WindAngleAutopilot/`
5. Launch the game!

## Configuration

Edit `BepInEx/config/com.specter.windangleautopilot.cfg` to customize:

- Keybinds (P, K, L, Semicolon)
- Angle adjustment step (default: 5°)
- PID gains (advanced users)

## How It Works

The mod uses reflection to:
1. Find your current boat's rudder via `GameState.currentBoat`
2. Read wind direction from `Wind.currentWind` or SailInfo's apparent wind
3. Control the rudder via `HingeJoint.spring.targetPosition` (same as the steering wheel)
4. Apply PID control to smoothly steer toward the target angle

## Compatibility

- Works alongside kerseb's heading autopilot (won't interfere)
- Compatible with SailInfo for apparent wind angle
- No performance impact when inactive

## Troubleshooting

**Autopilot not working?**
- Make sure you're on a boat with a rudder
- Press P while sailing (not in port)
- Check logs in `BepInEx/LogOutput.log`

**Steering feels sluggish or overshoots?**
- Edit the PID gains in the config file
- Increase Kp for faster response
- Increase Kd to reduce overshoot

## Credits

- Built using [BepInEx](https://github.com/BepInEx/BepInEx)
- Uses [HarmonyX](https://github.com/BepInEx/HarmonyX) for runtime patching
- Inspired by kerseb's AutoPilot mod
- Wind angle reading inspired by [SailInfo](https://github.com/Pr0SkyNesis/SailInfo)

## License

MIT License - feel free to modify and redistribute!

## Source Code

Source code available at: https://github.com/yourusername/WindAngleAutopilot
