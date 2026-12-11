using Godot;

namespace Movement.Core;

/// <summary>
/// Pure, engine-independent movement math (see docs/strafe-jumping-spec.md).
/// Kept free of node state so it can be unit tested in isolation.
/// </summary>
public static class MovementMath
{
	/// <summary>
	/// Projected-speed acceleration (spec §3).
	/// Only the velocity component along <paramref name="wishDir"/> is limited to
	/// <paramref name="wishSpeed"/>; total speed is never clamped.
	/// </summary>
	/// <param name="velocity">Current velocity (world space).</param>
	/// <param name="wishDir">Normalised horizontal wish direction.</param>
	/// <param name="wishSpeed">Cap for the projected speed (AirWishCap in air).</param>
	/// <param name="accelScaleSpeed">Speed used to scale the gain; the uncapped wish speed.</param>
	/// <param name="accel">Acceleration rate (GroundAccel or AirAccel).</param>
	/// <param name="dt">Tick length in seconds.</param>
	public static Vector3 Accelerate(
		Vector3 velocity, Vector3 wishDir, float wishSpeed, float accelScaleSpeed, float accel, float dt)
	{
		float current = velocity.Dot(wishDir);
		float addSpeed = wishSpeed - current;
		if (addSpeed <= 0f)
			return velocity;

		float gain = Mathf.Min(accel * dt * accelScaleSpeed, addSpeed);
		return velocity + gain * wishDir;
	}

	/// <summary>
	/// Source-style ground friction on the horizontal velocity. Below
	/// <paramref name="stopSpeed"/> a constant deceleration is used so the
	/// player comes to a full stop instead of decaying forever.
	/// </summary>
	public static Vector3 ApplyFriction(Vector3 velocity, float friction, float stopSpeed, float dt)
	{
		var horizontal = new Vector3(velocity.X, 0f, velocity.Z);
		float speed = horizontal.Length();
		if (speed < 0.001f)
			return new Vector3(0f, velocity.Y, 0f);

		float control = Mathf.Max(speed, stopSpeed);
		float drop = control * friction * dt;
		float newSpeed = Mathf.Max(speed - drop, 0f);
		horizontal *= newSpeed / speed;
		return new Vector3(horizontal.X, velocity.Y, horizontal.Z);
	}

	/// <summary>Clamps horizontal speed to <paramref name="maxSpeed"/>, keeping vertical velocity.</summary>
	public static Vector3 ClampHorizontal(Vector3 velocity, float maxSpeed)
	{
		var horizontal = new Vector3(velocity.X, 0f, velocity.Z);
		float speed = horizontal.Length();
		if (speed <= maxSpeed)
			return velocity;

		horizontal *= maxSpeed / speed;
		return new Vector3(horizontal.X, velocity.Y, horizontal.Z);
	}
}
