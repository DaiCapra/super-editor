using System.Numerics;
using Crypt;
using Super;

Game.Run<CryptGame>(new GameOptions { Title = "Crypt", Width = 1280, Height = 720 });

/// <summary>Lays out everything the player can carry in a row and turns it. It's what the editor's Play and check are tried with.</summary>
internal sealed class CryptGame(World world, Content content) : IGame
{
    private readonly List<Entity> _shown = [];

    public void Load()
    {
        var items = content.LoadAll<Item>("items");
        items.AddRule(new FoodHeals());
        items.AddRule(new UpgradesAreStronger(items));
        world.Spawn(new Camera(Position: new Vector3(0f, 1.6f, 5f), Target: new Vector3(0f, 0.4f, 0f)));
        world.Spawn(new Sun(Direction: new Vector3(1f, 2f, 1f), Color: new Vector3(3f)));
        float left = -(items.Count - 1) / 2f;
        foreach (var item in items)
        {
            _shown.Add(world.Spawn(Transform.At(new Vector3(left + _shown.Count, 0f, 0f)), new Model(item.Model)));
        }
    }

    public void Update(GameTime time)
    {
        var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, time.TickSeconds);
        foreach (var entity in _shown)
        {
            ref var transform = ref world.Get<Transform>(entity);
            transform.Rotation *= turn;
        }
    }
}
