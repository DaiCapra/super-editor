using System.Numerics;
using Super;
using Super.Testing;
using Super.Ui;

namespace SuperEditor.Tests;

/// <summary>
/// What tests of several parts of the editor do with a run: find what shows, and use the mouse and the keys on it.
/// Places are in interface units, as frames are.
/// </summary>
internal static class RunHelp
{
    extension(UiRect frame)
    {
        public Vector2 Middle => new(frame.X + frame.Width / 2f, frame.Y + frame.Height / 2f);
    }

    extension<TGame>(HeadlessRun<TGame> run)
        where TGame : class, IGame
    {
        /// <summary>Whether a view with this id shows.</summary>
        public bool Has(string id)
        {
            try
            {
                run.FrameOf(id);
                return true;
            }
            catch (InvalidOperationException)
            {
                return false;
            }
        }

        /// <summary>Whether a text that's just this shows.</summary>
        public bool Shows(string text) => run.ShownText.Any(shown => shown.Text == text);

        /// <summary>Presses these keys one after the other, and lets the editor see each.</summary>
        public void Press(params Key[] keys)
        {
            foreach (var key in keys)
            {
                run.Input.Press(key);
                run.Ticks(3);
            }
        }

        /// <summary>Presses a key while another is held, such as Ctrl.</summary>
        public void PressWith(Key held, Key key)
        {
            run.Input.Hold(held);
            run.Press(key);
            run.Input.Release(held);
            run.Ticks(1);
        }

        /// <summary>Types this into what has the keyboard.</summary>
        public void Type(string text)
        {
            run.Input.Type(text);
            run.Ticks(3);
        }

        /// <summary>Moves the mouse to a place, which it has to be told in pixels.</summary>
        public void MoveTo(Vector2 place, int ticks = 1)
        {
            run.Input.MoveMouse(place * run.UiScale);
            run.Ticks(ticks);
        }

        /// <summary>Turns the wheel over a place: up for a positive number of notches.</summary>
        public void Wheel(Vector2 place, float notches)
        {
            run.MoveTo(place);
            run.Input.Scroll(notches);
            run.Ticks(3);
        }

        /// <summary>Clicks the middle of the view with this id.</summary>
        public void Click(string id, MouseButton button = MouseButton.Left) => run.ClickAt(run.FrameOf(id).Middle, button);

        /// <summary>Clicks a place, with the button down and up again between two ticks.</summary>
        public void ClickAt(Vector2 place, MouseButton button = MouseButton.Left)
        {
            run.MoveTo(place);
            run.Input.Press(button);
            run.Ticks(3);
        }

        /// <summary>Picks the item with this label from the menu that's open.</summary>
        public void PickItem(string label) =>
            run.ClickAt(run.Elements.Single(element => element.Role == UiRole.MenuItem && element.Label == label).Frame.Middle);

        /// <summary>Presses a mouse button at a place and keeps it down.</summary>
        public void HoldAt(Vector2 place, MouseButton button = MouseButton.Left)
        {
            run.MoveTo(place);
            run.Input.Hold(button);
            run.Ticks(1);
        }

        public void LetGo(MouseButton button = MouseButton.Left, int ticks = 3)
        {
            run.Input.Release(button);
            run.Ticks(ticks);
        }

        /// <summary>Drags from a place by this much.</summary>
        public void Drag(Vector2 from, Vector2 by, MouseButton button = MouseButton.Left)
        {
            run.HoldAt(from, button);
            run.MoveTo(from + by, ticks: 2);
            run.LetGo(button);
        }

        /// <summary>Drags the view with this id to the middle of another, and lets it go there unless it's told not to.</summary>
        public void DragOnto(string id, string to, bool drop = true)
        {
            run.HoldAt(run.FrameOf(id).Middle);
            var end = run.FrameOf(to).Middle;
            run.MoveTo(end - new Vector2(0f, 6f));
            run.MoveTo(end, ticks: 2);
            if (drop)
            {
                run.LetGo();
            }
        }
    }
}
