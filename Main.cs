using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using System;
using System.Reflection;
using UnityEngine;

namespace WindAngleAutopilot
{
	[BepInPlugin(GUID, NAME, VERSION)]
	[BepInDependency("com.app24.sailwindmoddinghelper", BepInDependency.DependencyFlags.SoftDependency)]
	public class WindAngleAutopilot : BaseUnityPlugin
	{
		public const string GUID = "com.specter.windangleautopilot";
		public const string NAME = "Wind Angle Autopilot";
		public const string VERSION = "0.3.0";

		private static ManualLogSource log;
		private ConfigEntry<KeyCode> toggleKey;
		private ConfigEntry<KeyCode> decreaseAngleKey;
		private ConfigEntry<KeyCode> increaseAngleKey;
		private ConfigEntry<KeyCode> tackJibeKey;
		private ConfigEntry<float> angleAdjustStep;

		private bool active;
		private float targetWindAngle;
		private HingeJoint rudderJoint;
		private Rigidbody shipRb;
		private float maxRudderAngle;

		// PID state
		private float integral;
		private float lastError;
		private float lastTime;
		
		// Auto tack/jibe state
		private bool autoTacking;
		private float tackStartAngle;
		private float tackTargetAngle;
		private float tackStartTime;

		public void Awake()
		{
			log = Logger;
			toggleKey = Config.Bind("Controls", "Toggle", KeyCode.P, "Toggle wind-angle autopilot");
			decreaseAngleKey = Config.Bind("Controls", "TurnLeft", KeyCode.K, "Turn left (port)");
			increaseAngleKey = Config.Bind("Controls", "TurnRight", KeyCode.L, "Turn right (starboard)");
			tackJibeKey = Config.Bind("Controls", "TackJibe", KeyCode.Semicolon, "Auto tack/jibe to opposite side");
			angleAdjustStep = Config.Bind("Controls", "AngleStep", 5f, "Degrees to adjust per key press");
			log.LogInfo($"{NAME} {VERSION} loaded - P=toggle, K/L=adjust, ;=tack/jibe");
		}

		public void Update()
		{
			if (Input.GetKeyDown(toggleKey.Value))
			{
				ToggleAutopilot();
			}

			if (active)
			{
				// Handle tack/jibe
				if (Input.GetKeyDown(tackJibeKey.Value))
				{
					if (!autoTacking)
					{
						InitiateAutoTackJibe();
					}
					else
					{
						log.LogDebug("Tack/jibe key pressed but already tacking");
					}
				}

				// Handle angle adjustments (K=turn left, L=turn right, boat-relative)
				if (!autoTacking && Input.GetKeyDown(decreaseAngleKey.Value))
				{
					// Turn left (port) - decrease angle
					targetWindAngle -= angleAdjustStep.Value;
					targetWindAngle = Mathf.Clamp(targetWindAngle, -180f, 180f);
					log.LogInfo($"Target angle: {targetWindAngle:F0}° (turned left/port)");
				}
				if (!autoTacking && Input.GetKeyDown(increaseAngleKey.Value))
				{
					// Turn right (starboard) - increase angle
					targetWindAngle += angleAdjustStep.Value;
					targetWindAngle = Mathf.Clamp(targetWindAngle, -180f, 180f);
					log.LogInfo($"Target angle: {targetWindAngle:F0}° (turned right/starboard)");
				}

				ApplySteering();
			}
		}

		private void ToggleAutopilot()
		{
			if (!active)
			{
				// Try to find player's rudder
				if (!FindPlayerRudder())
				{
					log.LogWarning("No rudder found - are you on a boat?");
					return;
				}

				// Get current wind angle
				float? windAngle = GetWindAngle();
				if (!windAngle.HasValue)
				{
					log.LogWarning("Cannot detect wind angle");
					return;
				}

				// Activate
				targetWindAngle = windAngle.Value;
				integral = 0f;
				lastError = 0f;
				lastTime = Time.time;
				active = true;
				log.LogInfo($"Autopilot ON - holding {targetWindAngle:F0}° wind angle");
			}
			else
			{
				// Deactivate
				SetRudder(0f);
				active = false;
				autoTacking = false;
				rudderJoint = null;
				shipRb = null;
				log.LogInfo("Autopilot OFF");
			}
		}

		private bool FindPlayerRudder()
		{
			try
			{
				// Get current boat from GameState
				var gameStateType = Type.GetType("GameState, Assembly-CSharp");
				if (gameStateType == null) return false;

				var currentBoatField = gameStateType.GetField("currentBoat", BindingFlags.Public | BindingFlags.Static);
				if (currentBoatField == null) return false;

				var currentBoat = currentBoatField.GetValue(null) as Transform;
				if (currentBoat == null) return false;

				// Find Rudder component on current boat
				var rudderType = Type.GetType("Rudder, Assembly-CSharp");
				if (rudderType == null) return false;

				var rudder = currentBoat.GetComponentInChildren(rudderType);
				if (rudder == null) return false;

				// Get HingeJoint
				var rudderComp = rudder as Component;
				rudderJoint = rudderComp.GetComponent<HingeJoint>();
				if (rudderJoint == null) return false;
				maxRudderAngle = rudderJoint.limits.max;

				// Get ship rigidbody
				var shipRbField = rudderType.GetField("shipRigidbody", BindingFlags.Public | BindingFlags.Instance);
				if (shipRbField != null)
				{
					shipRb = shipRbField.GetValue(rudder) as Rigidbody;
				}

				return shipRb != null;
			}
			catch (Exception e)
			{
				log.LogError($"FindPlayerRudder error: {e}");
				return false;
			}
		}

		private void InitiateAutoTackJibe()
		{
			// Use current actual wind angle, not target
			float? currentAngle = GetWindAngle();
			if (!currentAngle.HasValue)
			{
				log.LogWarning("Cannot tack/jibe - no wind angle");
				return;
			}
			
			float absAngle = Mathf.Abs(currentAngle.Value);
			
			autoTacking = true;
			tackStartAngle = currentAngle.Value;
			tackStartTime = Time.time;
			
			if (absAngle < 90f)
			{
				// Close hauled - tack through the wind (cross 0°)
				tackTargetAngle = -tackStartAngle;
				log.LogInfo($"Initiating TACK from {tackStartAngle:F0}° to {tackTargetAngle:F0}° (through wind)");
			}
			else
			{
				// Reaching/running - jibe by turning downwind (around stern)
				tackTargetAngle = -tackStartAngle;
				log.LogInfo($"Initiating JIBE from {tackStartAngle:F0}° to {tackTargetAngle:F0}° (around stern)");
			}
		}

		private void ApplySteering()
		{
			if (rudderJoint == null || shipRb == null) return;

			float? currentAngle = GetWindAngle();
			if (!currentAngle.HasValue) return;

			// Handle auto-tacking transition
			if (autoTacking)
			{
				float tackDuration = Mathf.Abs(tackStartAngle) < 90f ? 8f : 10f; // Tack faster than jibe
				float tackProgress = (Time.time - tackStartTime) / tackDuration;
				
				if (tackProgress >= 1f)
				{
					// Tack complete
					targetWindAngle = tackTargetAngle;
					autoTacking = false;
					integral = 0f; // Reset integral on tack completion
					log.LogInfo($"Tack/jibe complete - now holding {targetWindAngle:F0}° (autoTacking={autoTacking})");
				}
				else
				{
					// Smoothly transition to target angle (use LerpAngle for proper circular interpolation)
					targetWindAngle = Mathf.LerpAngle(tackStartAngle, tackTargetAngle, tackProgress);
					log.LogDebug($"Tacking progress: {tackProgress:P0}, target={targetWindAngle:F0}°");
				}
			}

			float error = Mathf.DeltaAngle(currentAngle.Value, targetWindAngle);
			float deltaTime = Time.time - lastTime;

			if (deltaTime > 0.05f) // Update at ~20Hz
			{
				// PID - more aggressive tuning
				float p = error;
				integral += error * deltaTime;
				integral = Mathf.Clamp(integral, -50f, 50f);
				float d = (error - lastError) / deltaTime;

				float kp = 0.030f;  // Increased from 0.015
				float ki = 0.005f;  // Increased from 0.002
				float kd = 0.015f;  // Increased from 0.008

				float command = kp * p + ki * integral + kd * d;
				command = Mathf.Clamp(command, -1f, 1f);

				SetRudder(command);

				lastError = error;
				lastTime = Time.time;
			}
		}

		private float? GetWindAngle()
		{
			try
			{
				// Try SailInfo first for apparent wind
				var sailInfoType = Type.GetType("SailInfo.Hud, SailInfo");
				if (sailInfoType != null)
				{
					var instance = sailInfoType.GetProperty("Instance", BindingFlags.Public | BindingFlags.Static)?.GetValue(null, null);
					if (instance != null)
					{
						var awaProp = instance.GetType().GetProperty("ApparentWindAngleBoat", BindingFlags.Public | BindingFlags.Instance);
						if (awaProp != null)
						{
							float angle = (float)awaProp.GetValue(instance, null);
							return angle;
						}
					}
				}

				// Fallback: use Wind.currentWind static field
				if (shipRb == null) return null;

				var windType = Type.GetType("Wind, Assembly-CSharp");
				if (windType == null) return null;

				var currentWindField = windType.GetField("currentWind", BindingFlags.Public | BindingFlags.Static);
				if (currentWindField == null) return null;

				Vector3 windDir = (Vector3)currentWindField.GetValue(null);
				float windAngle = Vector3.SignedAngle(shipRb.transform.forward, windDir, Vector3.up);
				return windAngle;
			}
			catch (Exception e)
			{
				log.LogError($"GetWindAngle error: {e}");
			}
			return null;
		}

		private void SetRudder(float command)
		{
			if (rudderJoint == null) return;

			try
			{
				JointSpring spring = rudderJoint.spring;
				spring.targetPosition = maxRudderAngle * command;
				rudderJoint.spring = spring;
			}
			catch (Exception e)
			{
				log.LogError($"SetRudder error: {e}");
			}
		}
	}
}




