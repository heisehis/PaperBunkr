var library = Environment.App.GetLibraryBooks().ToList();
return new[] { new PluginBookGroup("all books", library, library.Count > 0 ? library[0].Id : (int?)null) };
