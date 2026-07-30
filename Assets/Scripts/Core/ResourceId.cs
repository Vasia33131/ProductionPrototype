using System;

namespace Production.Core
{
    /// <summary>
    /// Технический идентификатор ресурса.
    /// Отделён от отображаемого названия: переименование ресурса в UI не ломает рецепты и сохранённые данные.
    /// Сравнение строго ordinal, чтобы результат планирования не зависел от текущей культуры.
    /// </summary>
    public readonly struct ResourceId : IEquatable<ResourceId>, IComparable<ResourceId>
    {
        public static readonly ResourceId None = default;

        private readonly string _value;

        public ResourceId(string value)
        {
            _value = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }

        public string Value => _value ?? string.Empty;

        public bool IsEmpty => string.IsNullOrEmpty(_value);

        public bool Equals(ResourceId other) => string.Equals(_value, other._value, StringComparison.Ordinal);

        public override bool Equals(object obj) => obj is ResourceId other && Equals(other);

        public override int GetHashCode() => _value == null ? 0 : StringComparer.Ordinal.GetHashCode(_value);

        public int CompareTo(ResourceId other) => string.CompareOrdinal(_value, other._value);

        public override string ToString() => Value;

        public static bool operator ==(ResourceId left, ResourceId right) => left.Equals(right);

        public static bool operator !=(ResourceId left, ResourceId right) => !left.Equals(right);
    }
}
