namespace KeyboardStreamDeck
{

    public class HidKeyEventArgs : System.EventArgs
    {
        public byte   HidKeyCode { get; }
        public byte   Modifier   { get; }
        public bool   IsKeyDown  { get; }
        public byte[] RawReport  { get; }

        public HidKeyEventArgs(byte hidKeyCode, byte modifier, bool isKeyDown, byte[] rawReport)
        {
            HidKeyCode = hidKeyCode;
            Modifier   = modifier;
            IsKeyDown  = isKeyDown;
            RawReport  = rawReport;
        }
    }
}
