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

	/// <summary>
	/// Source-style ladder velocity (docs/ladders.md). The part of
	/// <paramref name="wishVelocity"/> that points into the ladder face is turned
	/// into movement up the ladder plane (away from the face: down); the rest is
	/// kept as sideways movement along the ladder.
	/// </summary>
	/// <param name="wishVelocity">View forward × forward speed + view right × side speed, pitch included.</param>
	/// <param name="ladderNormal">Unit normal of the ladder face, pointing toward the player. Must not be vertical.</param>
	/// <param name="onFloor">Standing on the floor: backing away from the ladder then also pushes off it.</param>
	/// <param name="pushOffSpeed">Speed added away from the ladder when backing off it on the floor.</param>
	public static Vector3 ClimbVelocity(Vector3 wishVelocity, Vector3 ladderNormal, bool onFloor, float pushOffSpeed)
	{
		if (wishVelocity.LengthSquared() < 1e-8f)
			return Vector3.Zero;

		float intoFace = wishVelocity.Dot(ladderNormal);
		Vector3 lateral = wishVelocity - ladderNormal * intoFace;
		// "Up" projected into the ladder plane: straight up for a vertical ladder.
		Vector3 ladderUp = (Vector3.Up - ladderNormal * ladderNormal.Y).Normalized();
		Vector3 velocity = lateral - ladderUp * intoFace;

		if (onFloor && intoFace > 0f)
			velocity += ladderNormal * pushOffSpeed;

		return velocity;
	}

	/// <summary>
	/// Scales the part of <paramref name="velocity"/> that runs sideways along a ladder
	/// (horizontal and parallel to its face) by <paramref name="factor"/>. That axis is
	/// perpendicular to both the face normal and the ladder's up direction, so this can be
	/// applied before or after <see cref="ClimbVelocity"/> with the same result.
	/// </summary>
	public static Vector3 ScaleLadderSideways(Vector3 velocity, Vector3 ladderNormal, float factor)
	{
		Vector3 side = Vector3.Up.Cross(ladderNormal).Normalized();
		return velocity - side * (velocity.Dot(side) * (1f - factor));
	}

	/// <summary>
	/// Distance from the centre of an axis-aligned box of <paramref name="size"/> to its
	/// side, measured along the horizontal direction <paramref name="dir"/>.
	/// </summary>
	public static float BoxExtentAlong(Vector3 size, Vector3 dir)
	{
		return 0.5f * (Mathf.Abs(dir.X) * size.X + Mathf.Abs(dir.Z) * size.Z);
	}

	/// <summary>
	/// Upward speed of a vault push-off (docs/vaulting.md): at least
	/// <paramref name="minUpSpeed"/>, and enough that a launch at
	/// <paramref name="forwardSpeed"/> covers <paramref name="distance"/> before
	/// falling back to its starting height (time aloft 2·up / gravity).
	/// </summary>
	public static float VaultLaunchUpSpeed(float distance, float forwardSpeed, float gravity, float minUpSpeed)
	{
		if (forwardSpeed <= 0f)
			return minUpSpeed;

		return Mathf.Max(minUpSpeed, gravity * distance / (2f * forwardSpeed));
	}

	/// <summary>
	/// Share of a vault push-off's forward speed kept for an obstacle <paramref name="height"/>
	/// high (docs/vaulting.md): all of it up to <paramref name="highHeight"/>, falling linearly
	/// to <paramref name="minFactor"/> at <paramref name="maxHeight"/>.
	/// </summary>
	public static float HighVaultSpeedScale(float height, float highHeight, float maxHeight, float minFactor)
	{
		if (height <= highHeight || maxHeight <= highHeight)
			return 1f;

		float t = Mathf.Min((height - highHeight) / (maxHeight - highHeight), 1f);
		return Mathf.Lerp(1f, minFactor, t);
	}

	/// <summary>Removes the part of <paramref name="v"/> that points against the unit direction <paramref name="dir"/>; the rest is kept.</summary>
	public static Vector3 RemoveOpposing(Vector3 v, Vector3 dir)
	{
		float along = v.Dot(dir);
		return along < 0f ? v - dir * along : v;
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
