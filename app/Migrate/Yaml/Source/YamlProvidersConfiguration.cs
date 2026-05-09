using System.Configuration;
using System.Xml;

namespace Nevnet.Sitecore.Migration.Yaml.Configuration
{
    public sealed class YamlProvidersSection : ConfigurationSection
    {
        [ConfigurationProperty("", IsDefaultCollection = true)]
        [ConfigurationCollection(typeof(YamlProviderElementCollection), AddItemName = "provider")]
        public YamlProviderElementCollection Providers => (YamlProviderElementCollection)this[""];
    }

    [ConfigurationCollection(typeof(YamlProviderElement), AddItemName = "provider")]
    public sealed class YamlProviderElementCollection : ConfigurationElementCollection
    {
        protected override ConfigurationElement CreateNewElement()
        {
            return new YamlProviderElement();
        }

        protected override object GetElementKey(ConfigurationElement element)
        {
            return ((YamlProviderElement)element).Name;
        }

        public new YamlProviderElement this[string name]
        {
            get
            {
                return (YamlProviderElement)BaseGet(name);
            }
        }
    }

    public sealed class YamlProviderElement : ConfigurationElement
    {
        [ConfigurationProperty("name", IsRequired = true, IsKey = true)]
        public string Name
        {
            get
            {
                return (string)this["name"];
            }
        }

        [ConfigurationProperty("fieldNormalization")]
        public YamlFieldNormalizationElement FieldNormalization
        {
            get
            {
                return (YamlFieldNormalizationElement)this["fieldNormalization"];
            }
        }

        protected override bool OnDeserializeUnrecognizedElement(string elementName, XmlReader reader)
        {
            reader.Skip();
            return true;
        }
    }

    public sealed class YamlFieldNormalizationElement : ConfigurationElement
    {
        [ConfigurationCollection(typeof(YamlNameCollectionElementCollection), AddItemName = "add")]
        [ConfigurationProperty("pipeDelimitedFieldTypes")]
        public YamlNameCollectionElementCollection PipeDelimitedFieldTypes
        {
            get
            {
                return (YamlNameCollectionElementCollection)this["pipeDelimitedFieldTypes"];
            }
        }

        [ConfigurationCollection(typeof(YamlGuidCollectionElementCollection), AddItemName = "add")]
        [ConfigurationProperty("seededFieldIds")]
        public YamlGuidCollectionElementCollection SeededFieldIds
        {
            get
            {
                return (YamlGuidCollectionElementCollection)this["seededFieldIds"];
            }
        }
    }

    [ConfigurationCollection(typeof(YamlNameElement), AddItemName = "add")]
    public sealed class YamlNameCollectionElementCollection : ConfigurationElementCollection
    {
        protected override ConfigurationElement CreateNewElement()
        {
            return new YamlNameElement();
        }

        protected override object GetElementKey(ConfigurationElement element)
        {
            return ((YamlNameElement)element).Name;
        }
    }

    public sealed class YamlNameElement : ConfigurationElement
    {
        [ConfigurationProperty("name", IsRequired = true, IsKey = true)]
        public string Name
        {
            get
            {
                return (string)this["name"];
            }
        }
    }

    [ConfigurationCollection(typeof(YamlGuidElement), AddItemName = "add")]
    public sealed class YamlGuidCollectionElementCollection : ConfigurationElementCollection
    {
        protected override ConfigurationElement CreateNewElement()
        {
            return new YamlGuidElement();
        }

        protected override object GetElementKey(ConfigurationElement element)
        {
            return ((YamlGuidElement)element).Id;
        }
    }

    public sealed class YamlGuidElement : ConfigurationElement
    {
        [ConfigurationProperty("id", IsRequired = true, IsKey = true)]
        public string Id
        {
            get
            {
                return (string)this["id"];
            }
        }
    }
}
