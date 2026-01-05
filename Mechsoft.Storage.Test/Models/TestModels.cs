using System;
using Mechsoft.Storage.Attributes;
using Mechsoft.Storage.Models;

using IgnoreAttribute = Mechsoft.Storage.Attributes.IgnoreAttribute;

namespace UniversalStorage.Tests.Models
{
	/// <summary>
	/// Test için kullanılan temel entity sınıfı
	/// </summary>
	[Table("Users")]
	public class User : BaseEntity
	{
		///// <summary>
		///// Kullanıcı ID'si (Primary Key, Auto Increment)
		///// </summary>
		//[PrimaryKey(autoIncrement: true)]
		//public int Id { get; set; }

		/// <summary>
		/// Kullanıcı adı
		/// </summary>
		[Column(MaxLength = 100)]
		[Index]
		public string Username { get; set; }

		/// <summary>
		/// Email adresi
		/// </summary>
		[Column(MaxLength = 255)]
		[Unique]
		public string Email { get; set; }

		/// <summary>
		/// Yaş
		/// </summary>
		[Nullable(true)]
		public int? Age { get; set; }

		///// <summary>
		///// Aktif mi
		///// </summary>
		//[DefaultValue(true)]
		//public bool IsActive { get; set; }

		///// <summary>
		///// Oluşturulma tarihi
		///// </summary>
		//public DateTime CreatedAt { get; set; }

		/// <summary>
		/// Bakiye
		/// </summary>
		[Nullable(true)]
		public decimal? Balance { get; set; }
	}

	/// <summary>
	/// Basit entity (attribute'sız, convention-based)
	/// </summary>
	public class Product : BaseEntity
	{
		///// <summary>
		///// Ürün ID'si (convention: Id isimli property primary key olur)
		///// </summary>
		//public int Id { get; set; }

		/// <summary>
		/// Ürün adı
		/// </summary>
		public string Name { get; set; }

		/// <summary>
		/// Fiyat
		/// </summary>
		public decimal Price { get; set; }

		/// <summary>
		/// Stok miktarı
		/// </summary>
		public int StockQuantity { get; set; }

		/// <summary>
		/// Kategori
		/// </summary>
		public string Category { get; set; }
	}

	/// <summary>
	/// Guid primary key'li entity
	/// </summary>
	[Table("Orders")]
	public class Order : BaseEntity
	{
		/// <summary>
		/// Sipariş ID'si (GUID)
		/// </summary>
		[Unique]
		[Index]
		public Guid OrderId { get; set; }

		/// <summary>
		/// Müşteri ID'si
		/// </summary>
		[Index]
		public int CustomerId { get; set; }

		/// <summary>
		/// Sipariş tarihi
		/// </summary>
		public DateTime OrderDate { get; set; }

		/// <summary>
		/// Toplam tutar
		/// </summary>
		public decimal TotalAmount { get; set; }

		/// <summary>
		/// Sipariş durumu
		/// </summary>
		public OrderStatus OrderStatus { get; set; }

		/// <summary>
		/// Notlar
		/// </summary>
		[Column("OrderNotes", MaxLength = 500)]
		[Nullable(true)]
		public string? Notes { get; set; }
	}

	/// <summary>
	/// Sipariş durumu enum'u
	/// </summary>
	public enum OrderStatus
	{
		/// <summary>
		/// Beklemede
		/// </summary>
		Pending = 0,

		/// <summary>
		/// Onaylandı
		/// </summary>
		Confirmed = 1,

		/// <summary>
		/// Kargoya verildi
		/// </summary>
		Shipped = 2,

		/// <summary>
		/// Teslim edildi
		/// </summary>
		Delivered = 3,

		/// <summary>
		/// İptal edildi
		/// </summary>
		Cancelled = 4
	}

	/// <summary>
	/// Ignore attribute testi için model
	/// </summary>
	[Table("Employees")]
	public class Employee : BaseEntity
	{
		///// <summary>
		///// Çalışan ID'si
		///// </summary>
		//[PrimaryKey]
		//public int Id { get; set; }

		/// <summary>
		/// İsim
		/// </summary>
		public string FirstName { get; set; }

		/// <summary>
		/// Soyisim
		/// </summary>
		public string LastName { get; set; }

		/// <summary>
		/// Tam isim (hesaplanmış, veritabanına kaydedilmez)
		/// </summary>
		[Ignore]
		public string FullName => $"{FirstName} {LastName}";

		/// <summary>
		/// Maaş
		/// </summary>
		public decimal Salary { get; set; }

		/// <summary>
		/// Departman
		/// </summary>
		[Index]
		public string Department { get; set; }
	}

	/// <summary>
	/// Schema değişikliği testi için V1 model
	/// </summary>
	[Table("Customers")]
	public class CustomerV1 : BaseEntity
	{
		//[PrimaryKey]
		//public int Id { get; set; }

		public string CustomerName { get; set; }

		public string Phone { get; set; }
	}

	/// <summary>
	/// Schema değişikliği testi için V2 model (yeni alanlar eklendi)
	/// </summary>
	[Table("Customers")]
	public class CustomerV2 : BaseEntity
	{
		//[PrimaryKey]
		//public int Id { get; set; }

		public string CustomerName { get; set; }

		public string Phone { get; set; }

		// Yeni eklenen alanlar
		[Nullable(true)]
		public string Email { get; set; }

		[Nullable(true)]
		public string Address { get; set; }

		[Nullable(true)]
		public DateTime? BirthDate { get; set; }
	}
}
