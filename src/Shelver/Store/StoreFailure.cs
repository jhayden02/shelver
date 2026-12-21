/***********************************************************************************************
*
*   StoreFailure.cs
*
*   Copyright (c) 2026 Josh Hayden (@jhayden02)
*
*   shelver is free software: you can redistribute it and/or modify
*   it under the terms of the GNU General Public License v3.0 as published
*   by the Free Software Foundation.
*
*   shelver is distributed in the hope that it will be useful,
*   but WITHOUT ANY WARRANTY; without even the implied warranty of
*   MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
*   GNU General Public License for more details.
*
*   You should have received a copy of the GNU General Public License
*   along with this program.  If not, see <https://www.gnu.org/licenses/>.
*
***********************************************************************************************/


namespace Shelver.Store;

public static class StoreFailure
{
    // These are the ways a store call fails: the store cannot be reached, it times out, or it
    // refuses the change. Any other exception is a bug and is left to the error page.
    public static bool Is(Exception exception)
    {
        return exception is HttpRequestException || exception is TaskCanceledException || exception is InvalidOperationException;
    }
}
