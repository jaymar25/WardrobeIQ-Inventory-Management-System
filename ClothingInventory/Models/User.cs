using System;
using System.Collections.Generic;
using System.Text;

namespace ClothingInventory.Models
{
   public class User
    {
        public int Id { get; set; }
        public string Username { get; set; } = "";
        public string Role { get; set; } = "";
        public bool IsStaff => Role == "Staff";
        public bool IsCustomer => Role == "Customer";
    }
}
