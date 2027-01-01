using System;
using System.Collections.Generic;

namespace ExifFileRenamer
{
     /// <summary>
     /// Provides buffer operations for reading and writing TIFF data in a specified byte order.
     /// </summary>
     /// <remarks>Supports aligned appends, 16-bit and 32-bit value conversion, and range validation.</remarks>
    internal sealed class TiffBufferHelper
    {
        private readonly List<byte> _buffer;
        private readonly bool _isLittleEndian;

        /// <summary>
        /// Initializes a new instance of the TiffBufferHelper class.
        /// </summary>
        /// <param name="buffer">The buffer containing the TIFF data.</param>
        /// <param name="isLittleEndian">A value indicating whether the TIFF data uses little-endian byte order.</param>
        /// <exception cref="ArgumentNullException">buffer is null.</exception>
        public TiffBufferHelper(List<byte> buffer, bool isLittleEndian)
        {
            this._buffer = buffer ?? throw new ArgumentNullException(nameof(buffer));
            this._isLittleEndian = isLittleEndian;
        }

        /// <summary>
        /// Returns a copy of a byte range from the buffer.
        /// </summary>
        /// <param name="offset">The zero-based starting position of the range.</param>
        /// <param name="length">The number of bytes to return.</param>
        /// <returns>A byte array containing the requested range.</returns>
        public byte[] GetRaw(int offset, int length)
        {
            this.CheckRange(offset, length);
            var result = new byte[length];
            for (int i = 0; i < length; i++)
                result[i] = this._buffer[offset + i];
            return result;
        }
        
        /// <summary>
        /// Appends data to the buffer, ensuring it is aligned.
        /// </summary>
        /// <param name="data">The data to append.</param>
        /// <returns>The offset of the appended data.</returns>
        public int AppendAligned(byte[] data)
        {
            if ((this._buffer.Count & 1) == 1)
                this._buffer.Add(0);
            int offset = this._buffer.Count;
            this._buffer.AddRange(data);
            return offset;
        }

        /// <summary>
        /// Reads a 16-bit unsigned integer from the buffer.
        /// </summary>
        /// <remarks>The byte order is determined by the buffer's endianness.</remarks>
        /// <param name="offset">The zero-based byte offset of the value.</param>
        /// <returns>The 16-bit unsigned integer value.</returns>
        public int ReadU16(int offset)
        {
            this.CheckRange(offset, 2);
            return this._isLittleEndian
                ? this._buffer[offset] | (this._buffer[offset + 1] << 8)
                : (this._buffer[offset] << 8) | this._buffer[offset + 1];
        }

        /// <summary>
        /// Reads a 16-bit unsigned integer from a buffer.
        /// </summary>
        /// <remarks>The byte order is determined by the configured endianness.</remarks>
        /// <param name="buffer">The buffer containing the 16-bit value.</param>
        /// <returns>The 16-bit unsigned integer as an <see cref="int"/>.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="buffer"/> is <see langword="null"/>.</exception>
        /// <exception cref="InvalidOperationException">The buffer contains fewer than two bytes.</exception>
        public int ReadU16(byte[] buffer)
        {
            if (buffer == null) throw new ArgumentNullException(nameof(buffer));
            if (buffer.Length < 2)
                throw new InvalidOperationException("EXIF structure is corrupt (offset out of range).");
            return this._isLittleEndian
                ? buffer[0] | (buffer[1] << 8)
                : (buffer[0] << 8) | buffer[1];
        }

        /// <summary>
        /// Reads an unsigned 32-bit integer at the specified offset.
        /// </summary>
        /// <param name="offset">The zero-based offset of the first byte to read.</param>
        /// <returns>The unsigned 32-bit integer encoded according to the configured byte order.</returns>
        public uint ReadU32(int offset)
        {
            this.CheckRange(offset, 4);
            return this._isLittleEndian
                ? (uint)(this._buffer[offset] | (this._buffer[offset + 1] << 8) | (this._buffer[offset + 2] << 16) | (this._buffer[offset + 3] << 24))
                : (uint)((this._buffer[offset] << 24) | (this._buffer[offset + 1] << 16) | (this._buffer[offset + 2] << 8) | this._buffer[offset + 3]);
        }

        /// <summary>
        /// Writes a byte value at the specified offset.
        /// </summary>
        /// <param name="offset">The zero-based offset at which to write the value.</param>
        /// <param name="value">The byte value to write.</param>
        public void WriteByte(int offset, byte value)
        {
            this.CheckRange(offset, 1);
            this._buffer[offset] = value;
        }

        /// <summary>
        /// Writes a 16-bit unsigned value to the buffer at the specified offset.
        /// </summary>
        /// <remarks>The value is written using the configured byte order.</remarks>
        /// <param name="offset">The zero-based offset at which to write the value.</param>
        /// <param name="value">The 16-bit unsigned value to write.</param>
        public void WriteU16(int offset, ushort value)
        {
            this.CheckRange(offset, 2);
            if (this._isLittleEndian) { 
                this._buffer[offset] = (byte)value; 
                this._buffer[offset + 1] = (byte)(value >> 8); 
            }
            else { 
                this._buffer[offset] = (byte)(value >> 8); 
                this._buffer[offset + 1] = (byte)value; 
            }
        }

        /// <summary>
        /// Writes an unsigned 32-bit value to the buffer.
        /// </summary>
        /// <param name="offset">The zero-based starting position in the buffer.</param>
        /// <param name="value">The unsigned 32-bit value to write.</param>
        public void WriteU32(int offset, uint value)
        {
            this.CheckRange(offset, 4);
            var bytes = this.U32Bytes(value);
            for (int i = 0; i < 4; i++)
                this._buffer[offset + i] = bytes[i];
        }

        /// <summary>
        /// Converts a 32-bit unsigned integer to a four-byte array using the configured byte order.
        /// </summary>
        /// <param name="value">The 32-bit unsigned integer to convert.</param>
        /// <returns>A four-byte array representing the value in little-endian or big-endian byte order.</returns>
        public byte[] U32Bytes(uint value)
        {
            return this._isLittleEndian
                ? new[] { (byte)value, (byte)(value >> 8), (byte)(value >> 16), (byte)(value >> 24) }
                : new[] { (byte)(value >> 24), (byte)(value >> 16), (byte)(value >> 8), (byte)value };
        }

        /// <summary>
        /// Appends a 16-bit unsigned integer to the buffer using the configured byte order.
        /// </summary>
        /// <param name="value">The 16-bit unsigned integer to append.</param>
        public void AppendU16(ushort value)
        {
            if (this._isLittleEndian) { 
                this._buffer.Add((byte)value); 
                this._buffer.Add((byte)(value >> 8)); }
            else { 
                this._buffer.Add((byte)(value >> 8)); 
                this._buffer.Add((byte)value); 
            }
        }

        /// <summary>
        /// Appends a 32-bit unsigned integer to the buffer.
        /// </summary>
        /// <param name="value">The 32-bit unsigned integer to append.</param>
        public void AppendU32(uint value)
        {
            this._buffer.AddRange(this.U32Bytes(value));
        }


        /// <summary>
        /// Validates that an offset and length identify a range within the buffer.
        /// </summary>
        /// <param name="offset">The starting position of the range.</param>
        /// <param name="length">The number of elements in the range.</param>
        /// <exception cref="InvalidOperationException">The range is outside the buffer or the EXIF structure is corrupt.</exception>
        private void CheckRange(int offset, int length)
        {
            if (offset < 0 || length < 0 || offset > this._buffer.Count - length)
                throw new InvalidOperationException("EXIF structure is corrupt (offset out of range).");
        }
    }
}
