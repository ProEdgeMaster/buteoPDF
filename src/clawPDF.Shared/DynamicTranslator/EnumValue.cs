namespace ButeoPDF.Shared.DynamicTranslator
{
    public class EnumValue<T>
    {
        public EnumValue()
        {
        }

        public EnumValue(string name, T value)
        {
            Name = name;
            Value = value;
        }

        public string Name { get; set; }
        public T Value { get; set; }

        public override string ToString()
        {
            return Name ?? (Value != null ? Value.ToString() : "");
        }
    }
}
