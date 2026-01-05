using System;

namespace Mechsoft.Storage.Attributes
{
    /// <summary>
    /// Defines a relationship to another table/entity.
    /// Used for explicit loading of related data.
    /// </summary>
    [AttributeUsage(AttributeTargets.Property)]
    public class ForeignTableAttribute : Attribute
    {
        /// <summary>
        /// Name of the foreign table
        /// </summary>
        public string TableName { get; }

        /// <summary>
        /// Name of the column in this entity that holds the foreign key value
        /// </summary>
        public string ForeignKeyColumn { get; }

        public ForeignTableAttribute(string tableName, string foreignKeyColumn)
        {
            TableName = tableName;
            ForeignKeyColumn = foreignKeyColumn;
        }
    }
}
