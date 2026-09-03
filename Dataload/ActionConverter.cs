using System;
using YamlDotNet.Core;
using YamlDotNet.Core.Events;
using YamlDotNet.Serialization;


namespace SpaceMercsVibed
{
    public class ActionTypeConverter : IYamlTypeConverter
    {
        public bool Accepts(Type type) => type == typeof(Action<CompanyRecord>);

        public object ReadYaml(IParser parser, Type type, ObjectDeserializer rootDeserializer)
        {
            var scalar = parser.Consume<Scalar>();
            var key = scalar.Value;

            if (string.IsNullOrWhiteSpace(key))
                return null;

            if (EffectRegistry.CompanyLevelEffects.TryGetValue(key, out var action))
                return action;

            throw new YamlException(scalar.Start, scalar.End,
                $"Action key '{key}' was not found in ActionRegistry.AllActions.");
        }

        public void WriteYaml(IEmitter emitter, object value, Type type, ObjectSerializer serializer)
        {
            // Optional – only needed if you also want to *write* YAML.
            // Finding the key from a delegate is non-trivial; you can leave this
            // as a no-op or implement a reverse lookup if required.
            emitter.Emit(new Scalar(null, "/* action */"));
        }
    }
}