using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Text;
using System.Windows.Forms;
using ClothingInventory.Data;
using ClothingInventory.Services;
namespace ClothingInventory.Forms
{
    public partial class Login : Form
    {
        public Login()
        {
            InitializeComponent();
            loginViews3.LoginSucceeded += LoginViews3_LoginSucceeded;
            Shown += (s, e) => ActiveControl = null;
        }

        private void LoginViews3_LoginSucceeded(object? sender, (string User, string Role) result)
        {

            Form next;                                     
            Func<bool> loggedOut;                      

            if (result.Role == "Staff")
            {
                var staff = new StaffForm();
                next = staff;
                loggedOut = () => staff.LoggedOut;
            }
            else if (result.Role == "Customer")
            {
                var customer = new CustomerForm();
                next = customer;
                loggedOut = () => customer.LoggedOut;
            }
            else
            {
                Theme.Snack(this, "This account has no valid role.", true);
                Session.CurrentUser = null;
                loginViews3.ResetForm();
                return;
            }

            next.FormClosed += (s, args) =>
            {
                Session.CurrentUser = null;
                if (loggedOut())
                {
                    loginViews3.ResetForm();
                    Show();
                    ActiveControl = null;
                }
                else Close();
            };

            Hide();
            next.StartPosition = FormStartPosition.CenterScreen;
            next.Show();
        }
    }
}