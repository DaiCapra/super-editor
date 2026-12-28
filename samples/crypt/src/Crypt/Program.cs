using System.Numerics;
using Crypt;
using Super;

Game.Run<CryptGame>(new GameOptions { Title = "Crypt", Width = 1280, Height = 720 });

/// <summary>
/// Opens the crypt, and lays out everything the player can carry in a row in it and turns it.
/// It's what the editor's Play and check are tried with.
/// </summary>
internal sealed class CryptGame(World world, Content content, Scenes scenes) : IGame
{
    private readonly List<Entity> _shown = [];
    private bool _lit;

    public void Load()
    {
        var items = content.LoadAll<Item>("items");
        items.AddRule(new FoodHeals());
        items.AddRule(new UpgradesAreStronger(items));

        // The newest camera is the one that's seen, so one the scene has takes over from this.
        world.Spawn(new Camera(Position: new Vector3(0f, 2.6f, 4.2f), Target: new Vector3(0f, 0.6f, 0f)));
        scenes.Go("crypt");
        ShowItems(items);
    }

    public void Update(GameTime time)
    {
        Light();
        var turn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, time.TickSeconds);
        foreach (var entity in _shown)
        {
            ref var transform = ref world.Get<Transform>(entity);
            transform.Rotation *= turn;
        }
    }

    private void ShowItems(Catalog<Item> items)
    {
        float left = -(items.Count - 1) / 2f;
        foreach (var item in items)
        {
            _shown.Add(world.Spawn(Transform.At(new Vector3(left + _shown.Count, 0f, 1f)), new Model(item.Model)));
        }
    }

    /// <summary>Gives a scene with no sun of its own one, once it's there. Two suns would both shine.</summary>
    private void Light()
    {
        if (_lit || scenes.Current is null)
        {
            return;
        }

        _lit = true;
        foreach (var _ in world.Query<Sun>())
        {
            return;
        }

        world.Spawn(new Sun(Direction: new Vector3(1f, 2f, 1f), Color: new Vector3(3f)));
    }
}
