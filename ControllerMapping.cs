namespace UnlimitedOC
{
    public static class ControllerMapping
    {
        public static string GetConfirmGlyph(ControllerType type) =>
            type switch
            {
                ControllerType.PlayStation => "✕",
                ControllerType.Switch => "A",
                _ => "A"
            };

        public static string GetEditGlyph(ControllerType type) =>
            type switch
            {
                ControllerType.PlayStation => "□",
                ControllerType.Switch => "X",
                _ => "X"
            };

        public static string GetDeleteGlyph(ControllerType type) =>
            type switch
            {
                ControllerType.PlayStation => "△",
                ControllerType.Switch => "Y",
                _ => "Y"
            };

        public static string GetHintText(ControllerType type) =>
            type switch
            {
                ControllerType.PlayStation =>
                    "D-Pad — навигация по меню, ✕ — выбрать / добавить, □ — редактировать, △ — удалить, ◯ — назад.",
                ControllerType.Switch =>
                    "D-Pad — навигация по меню, A — выбрать / добавить, X — редактировать, Y — удалить, B — назад.",
                _ =>
                    "D-Pad — навигация по меню, A — выбрать / добавить, X — редактировать, Y — удалить, B — назад."
            };
    }
}
