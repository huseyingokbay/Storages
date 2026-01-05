using System;
using Mechsoft.Storage.Attributes;

namespace Mechsoft.Storage.Models
{
    /// <summary>
    /// Tüm entity'lerin türeyebileceği temel sınıf.
    /// Her tabloda bulunması gereken standart alanları içerir.
    /// </summary>
    public abstract class BaseEntity
    {
        /// <summary>
        /// Primary key - Otomatik artan ID
        /// </summary>
        [PrimaryKey(autoIncrement: true)]
        [Column(Order = -999)]
        public int Id { get; set; }

        /// <summary>
        /// Kayıt adı/başlığı
        /// </summary>
        [Column(MaxLength = 255, Order = -998)]
        [Nullable(false)]
		public string Name { get; set; }

        /// <summary>
        /// Kayıt durumu (aktif/pasif vb.)
        /// </summary>
        [DefaultValue(0)]
		[Column(Order = 900)]
		public bool Status { get; set; }

		/// <summary>
		/// Oluşturulma tarihi
		/// </summary>
		[Column(Order = 910)]
		public DateTime CreatedDate { get; set; }

        /// <summary>
        /// Güncellenme tarihi
        /// </summary>
        [Nullable(true)]
		[Column(Order = 920)]
		public DateTime? UpdatedDate { get; set; }

        /// <summary>
        /// Silinme tarihi (soft delete için)
        /// </summary>
        [Nullable(true)]
		[Column(Order = 930)]
		public DateTime? DeletedDate { get; set; }
    }
}

