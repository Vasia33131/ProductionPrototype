using System;
using System.Collections.Generic;
using Production.Core;
using UnityEngine;

namespace Production.Data
{
    /// <summary>
    /// Рецепт как единица данных. Входы ссылаются на ассеты ресурсов, а не на строки,
    /// поэтому опечатка в идентификаторе невозможна, а битая ссылка видна прямо в инспекторе.
    /// </summary>
    [CreateAssetMenu(menuName = "Production/Recipe", fileName = "Recipe", order = 1)]
    public sealed class RecipeAsset : ScriptableObject
    {
        [Serializable]
        public struct Input
        {
            public ResourceDefinitionAsset Resource;
            public int Amount;
        }

        [SerializeField] private string _recipeId;
        [SerializeField] private ResourceDefinitionAsset _output;
        [SerializeField, Min(1)] private int _outputAmount = 1;
        [SerializeField, Min(0f)] private float _durationSeconds = 1f;
        [SerializeField] private List<Input> _inputs = new List<Input>();

        public string RecipeId => _recipeId;

        public ResourceDefinitionAsset Output => _output;

        /// <summary>
        /// Возвращает null, если ассет заполнен не полностью: сборка каталога сообщит об этом явной ошибкой.
        /// </summary>
        public RecipeDefinition ToDefinition()
        {
            if (_output == null)
            {
                return null;
            }

            var inputs = new List<ResourceAmount>(_inputs.Count);
            foreach (var input in _inputs)
            {
                if (input.Resource == null)
                {
                    return null;
                }

                inputs.Add(new ResourceAmount(input.Resource.ResourceId, input.Amount));
            }

            var id = string.IsNullOrWhiteSpace(_recipeId) ? name : _recipeId;
            return new RecipeDefinition(id, _output.ResourceId, _outputAmount, inputs, _durationSeconds);
        }

#if UNITY_EDITOR
        internal void Configure(
            string recipeId,
            ResourceDefinitionAsset output,
            int outputAmount,
            float durationSeconds,
            List<Input> inputs)
        {
            _recipeId = recipeId;
            _output = output;
            _outputAmount = outputAmount;
            _durationSeconds = durationSeconds;
            _inputs = inputs;
        }
#endif
    }
}
