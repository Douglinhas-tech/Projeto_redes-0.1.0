using JoltPhysicsSharp;
using Server1._2.ENGINE;
using System.Numerics;

public class CharacterController
{
    #region PRIVATE FIELDS
    private readonly CharacterVirtual _character;
    private readonly PhysicsSystem _physicsSystem;

    private float _gravity = -19.62f;
    private float _jumpSpeed = 8.5f;
    private float _moveSpeed = 7.0f;

    private readonly ExtendedUpdateSettings _updateSettings;
    #endregion

    #region CONSTRUCTOR
    public CharacterController(CharacterVirtual character, PhysicsSystem physicsSystem)
    {
        _character = character;
        _physicsSystem = physicsSystem;

        _updateSettings = new ExtendedUpdateSettings
        {
            StickToFloorStepDown = new Vector3(0, -0.5f, 0),
            WalkStairsStepUp = new Vector3(0, 0.4f, 0),
            WalkStairsMinStepForward = 0.02f,
            WalkStairsStepForwardTest = 0.15f
        };
    }
    #endregion

    #region UPDATE LOGIC
    public void Update(float deltaTime, float moveX, float moveZ, bool jump, float mouseYaw)
    {
        Vector3 currentVelocity = _character.LinearVelocity;

        if (!IsOnGround())
        {
            currentVelocity.Y += _gravity * deltaTime;
        }
        else
        {
            if (currentVelocity.Y < 0) currentVelocity.Y = -0.1f;
            if (jump) currentVelocity.Y = _jumpSpeed;
        }

        Matrix4x4 rotation = Matrix4x4.CreateRotationY(mouseYaw);
        Vector3 moveDir = Vector3.Transform(new Vector3(moveX, 0, moveZ), rotation);

        _character.LinearVelocity = new Vector3(
            moveDir.X * _moveSpeed,
            currentVelocity.Y,
            moveDir.Z * _moveSpeed
        );

        _character.ExtendedUpdate(
            deltaTime,
            _updateSettings,
            EngineJolt.Layers.Moving,
            _physicsSystem,
            null,
            null
        );
    }
    #endregion

    #region GROUND DETECTION
    private bool IsOnGround()
    {
        int numContacts = _character.GetNumActiveContacts();

        for (int i = 0; i < numContacts; i++)
        {
            var contact = _character.GetActiveContact(i);

            if (contact.SurfaceNormal.Y > 0.6f) { return true; }
        }
        return false;
    }
    #endregion
}