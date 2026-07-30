namespace Production.Core
{
    public enum ResourceKind
    {
        /// <summary>Не производится рецептами, попадает в инвентарь только через действия пользователя.</summary>
        Basic = 0,

        /// <summary>Производится рецептом.</summary>
        Craftable = 1
    }

    /// <summary>
    /// Определение ресурса: описывает сам ресурс, но не его количество.
    /// Количество живёт отдельно, в <see cref="Inventory"/>.
    /// </summary>
    public sealed class ResourceDefinition
    {
        public ResourceDefinition(ResourceId id, string displayName, ResourceKind kind)
        {
            Id = id;
            DisplayName = string.IsNullOrWhiteSpace(displayName) ? id.Value : displayName.Trim();
            Kind = kind;
        }

        public ResourceId Id { get; }

        public string DisplayName { get; }

        public ResourceKind Kind { get; }

        public bool IsBasic => Kind == ResourceKind.Basic;

        public override string ToString() => $"{DisplayName} ({Id})";
    }
}
