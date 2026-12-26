using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text;

namespace LazyCat.Editor.Dto
{

    public class PropertyItem
    {
        public object Owner { get; set; }

        public PropertyInfo PropertyInfo { get; set; }

        public Type CustomControlType { get; set; }
    }
}
