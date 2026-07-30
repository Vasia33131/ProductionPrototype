using Production.Core;
using UnityEngine;

namespace Production.Data
{
    /// <summary>
    /// Ресурс как единица данных. Новый ресурс добавляется созданием такого ассета
    /// и включением его в <see cref="ProductionDatabase"/> — код при этом не меняется.
    /// </summary>
    [CreateAssetMenu(menuName = "Production/Resource", fileName = "Resource", order = 0)]
    public sealed class ResourceDefinitionAsset : ScriptableObject
    {
        [Tooltip("Технический идентификатор. Не совпадает с отображаемым названием и не меняется при переводе.")]
        [SerializeField] private string _id;

        [Tooltip("Название для интерфейса.")]
        [SerializeField] private string _displayName;

        [Tooltip("Базовые ресурсы добавляются пользователем, производимые создаются рецептами.")]
        [SerializeField] private ResourceKind _kind = ResourceKind.Basic;

        public string Id => _id;

        public ResourceId ResourceId => new ResourceId(_id);

        public string DisplayName => _displayName;

        public ResourceKind Kind => _kind;

        public ResourceDefinition ToDefinition() => new ResourceDefinition(ResourceId, _displayName, _kind);

#if UNITY_EDITOR
        internal void Configure(string id, string displayName, ResourceKind kind)
        {
            _id = id;
            _displayName = displayName;
            _kind = kind;
        }
#endif
    }
}
