using Straylight.Engine.Managers.Input;

namespace Straylight.Samples.InputBoard;

/// <summary>The keys the board shows, laid out as a full-size keyboard's main block and arrows, 18.5 keys wide and 6 rows high.</summary>
public static class KeyboardLayout
{
    public const float Columns = 18.5f;
    public const float Rows = 6;

    public static readonly BoardKey[] Keys = CreateKeys();

    private static BoardKey[] CreateKeys()
    {
        BoardKey[] keys = new BoardKey[87];
        int count = 0;

        // The function row.
        keys[count++] = new BoardKey(Key.Escape, 0, 0, 1);
        for (int index = 0; index < 12; index++)
        {
            float gap = (index / 4) * 0.5f;
            keys[count++] = new BoardKey((Key)((int)Key.F1 + index), 2 + index + gap, 0, 1);
        }

        // The number row.
        keys[count++] = new BoardKey(Key.GraveAccent, 0, 1, 1);
        for (int index = 0; index < 9; index++)
        {
            keys[count++] = new BoardKey((Key)((int)Key.Number1 + index), 1 + index, 1, 1);
        }

        keys[count++] = new BoardKey(Key.Number0, 10, 1, 1);
        keys[count++] = new BoardKey(Key.Minus, 11, 1, 1);
        keys[count++] = new BoardKey(Key.Equal, 12, 1, 1);
        keys[count++] = new BoardKey(Key.Backspace, 13, 1, 2);

        count = AddRow(keys, count, "QWERTYUIOP", 1.5f, 2);
        keys[count++] = new BoardKey(Key.Tab, 0, 2, 1.5f);
        keys[count++] = new BoardKey(Key.LeftBracket, 11.5f, 2, 1);
        keys[count++] = new BoardKey(Key.RightBracket, 12.5f, 2, 1);
        keys[count++] = new BoardKey(Key.BackSlash, 13.5f, 2, 1.5f);

        count = AddRow(keys, count, "ASDFGHJKL", 1.75f, 3);
        keys[count++] = new BoardKey(Key.CapsLock, 0, 3, 1.75f);
        keys[count++] = new BoardKey(Key.Semicolon, 10.75f, 3, 1);
        keys[count++] = new BoardKey(Key.Apostrophe, 11.75f, 3, 1);
        keys[count++] = new BoardKey(Key.Enter, 12.75f, 3, 2.25f);

        count = AddRow(keys, count, "ZXCVBNM", 2.25f, 4);
        keys[count++] = new BoardKey(Key.ShiftLeft, 0, 4, 2.25f);
        keys[count++] = new BoardKey(Key.Comma, 9.25f, 4, 1);
        keys[count++] = new BoardKey(Key.Period, 10.25f, 4, 1);
        keys[count++] = new BoardKey(Key.Slash, 11.25f, 4, 1);
        keys[count++] = new BoardKey(Key.ShiftRight, 12.25f, 4, 2.75f);

        keys[count++] = new BoardKey(Key.ControlLeft, 0, 5, 1.25f);
        keys[count++] = new BoardKey(Key.SuperLeft, 1.25f, 5, 1.25f);
        keys[count++] = new BoardKey(Key.AltLeft, 2.5f, 5, 1.25f);
        keys[count++] = new BoardKey(Key.Space, 3.75f, 5, 6.25f);
        keys[count++] = new BoardKey(Key.AltRight, 10, 5, 1.25f);
        keys[count++] = new BoardKey(Key.SuperRight, 11.25f, 5, 1.25f);
        keys[count++] = new BoardKey(Key.Menu, 12.5f, 5, 1.25f);
        keys[count++] = new BoardKey(Key.ControlRight, 13.75f, 5, 1.25f);

        keys[count++] = new BoardKey(Key.Up, 16.5f, 4, 1);
        keys[count++] = new BoardKey(Key.Left, 15.5f, 5, 1);
        keys[count++] = new BoardKey(Key.Down, 16.5f, 5, 1);
        keys[count++] = new BoardKey(Key.Right, 17.5f, 5, 1);

        BoardKey[] used = new BoardKey[count];
        System.Array.Copy(keys, used, count);
        return used;
    }

    /// <summary>Adds a row of letter keys from the first at <paramref name="x"/>; letters are numbered in order, A first.</summary>
    private static int AddRow(BoardKey[] keys, int count, string letters, float x, float y)
    {
        for (int index = 0; index < letters.Length; index++)
        {
            Key key = (Key)((int)Key.A + (letters[index] - 'A'));
            keys[count++] = new BoardKey(key, x + index, y, 1);
        }

        return count;
    }
}
