using System;
using System.Drawing;
using System.IO;
using System.Reflection;

namespace ParkingSystem.App.UI
{
    /// <summary>
    /// هوية "عدن باركنج": الاسم والشعار والصور المضمّنة داخل البرنامج.
    /// الصور موجودة في مجلد Resources، وملفات التصميم الأصلية (SVG) في assets/brand.
    ///
    /// كل دالة ترجع نسخة جديدة من الصورة، فيمكن التخلص منها (Dispose) بأمان.
    /// </summary>
    public static class Brand
    {
        public const string ProductName = "عدن باركنج";
        public const string ProductNameEnglish = "ADEN PARKING";

        /// <summary>الشعار الملون (للشاشات).</summary>
        public static Image CreateLogo() { return LoadImage("logo.png"); }

        /// <summary>الشعار بالأبيض والأسود (للطابعة الحرارية).</summary>
        public static Image CreateMonoLogo() { return LoadImage("logo-mono.png"); }

        /// <summary>صورة الجانب في شاشة تسجيل الدخول.</summary>
        public static Image CreateLoginPanel() { return LoadImage("login-panel.png"); }

        /// <summary>أيقونة البرنامج (شريط المهام وأعلى النوافذ).</summary>
        public static Icon CreateIcon()
        {
            using (Stream stream = Open("app.ico"))
            {
                return stream == null ? null : new Icon(stream);
            }
        }

        private static Image LoadImage(string name)
        {
            using (Stream stream = Open(name))
            {
                if (stream == null) return null;
                using (Image image = Image.FromStream(stream))
                {
                    return new Bitmap(image);
                }
            }
        }

        private static Stream Open(string name)
        {
            return Assembly.GetExecutingAssembly().GetManifestResourceStream("Brand." + name);
        }
    }
}
