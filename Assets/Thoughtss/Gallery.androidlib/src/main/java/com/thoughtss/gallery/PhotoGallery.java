package com.thoughtss.gallery;

import android.content.ContentResolver;
import android.content.ContentValues;
import android.content.Context;
import android.graphics.Bitmap;
import android.graphics.BitmapFactory;
import android.graphics.Canvas;
import android.graphics.Color;
import android.graphics.Matrix;
import android.graphics.Paint;
import android.graphics.Typeface;
import android.media.MediaScannerConnection;
import android.net.Uri;
import android.os.Build;
import android.os.Environment;
import android.provider.MediaStore;
import android.text.Layout;
import android.text.StaticLayout;
import android.text.TextPaint;
import android.text.TextUtils;
import java.io.File;
import java.io.FileOutputStream;
import java.io.IOException;
import java.io.OutputStream;

public final class PhotoGallery {
    private PhotoGallery() {}

    public static void save(Context context, byte[] png, String filename, String label,
                            String phrase, float[] stickerCorners) throws IOException {
        Bitmap frame = BitmapFactory.decodeByteArray(png, 0, png.length);
        if (frame == null) {
            throw new IOException("Unable to decode the camera frame");
        }

        Bitmap photo = frame;
        try {
            if (!phrase.isEmpty() && stickerCorners.length == 8) {
                photo = frame.copy(Bitmap.Config.ARGB_8888, true);
                if (photo == null) {
                    throw new IOException("Unable to create the photo");
                }
                drawSticker(photo, label, phrase, stickerCorners);
            }

            if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.Q) {
                publish(context.getContentResolver(), photo, filename);
            } else {
                publishLegacy(context, photo, filename);
            }
        } finally {
            if (photo != null && photo != frame) {
                photo.recycle();
            }
            frame.recycle();
        }
    }

    private static void drawSticker(Bitmap photo, String label, String phrase, float[] corners) {
        final int width = 424;
        final int height = 154;
        final int padding = 48;
        float[] target = new float[8];
        for (int i = 0; i < 8; i += 2) {
            target[i] = corners[i] * photo.getWidth();
            target[i + 1] = corners[i + 1] * photo.getHeight();
        }
        Matrix projection = new Matrix();
        if (!projection.setPolyToPoly(new float[]{0, 0, width, 0, width, height, 0, height}, 0, target, 0, 4)) {
            return;
        }

        Canvas canvas = new Canvas(photo);
        canvas.concat(projection);
        TextPaint textPaint = new TextPaint(Paint.ANTI_ALIAS_FLAG);
        textPaint.setColor(Color.rgb(19, 17, 26));
        textPaint.setTypeface(Typeface.create("sans-serif", Typeface.BOLD));
        textPaint.setTextSize(31);
        StaticLayout text = phraseLayout(phrase, textPaint, width - padding * 2);
        if (text.getLineCount() > 2) {
            textPaint.setTextSize(24);
            text = phraseLayout(phrase, textPaint, width - padding * 2);
        }

        Paint paint = new Paint(Paint.ANTI_ALIAS_FLAG);
        paint.setColor(Color.rgb(105, 75, 141));
        canvas.drawRoundRect(1, 2, 423, 134, 66, 66, paint);
        canvas.drawCircle(214, 142, 6, paint);
        canvas.drawCircle(203, 150, 3.5f, paint);
        paint.setColor(Color.rgb(208, 183, 255));
        canvas.drawRoundRect(4, 5, 420, 131, 63, 63, paint);
        canvas.drawCircle(214, 142, 3, paint);
        canvas.drawCircle(203, 150, 1, paint);
        paint.setColor(Color.rgb(81, 52, 110));
        paint.setTypeface(textPaint.getTypeface());
        paint.setTextSize(18);
        paint.setTextAlign(Paint.Align.CENTER);
        canvas.drawText(label, width / 2f, 37f, paint);
        canvas.translate(padding, 81f - text.getHeight() / 2f);
        text.draw(canvas);
    }

    private static StaticLayout phraseLayout(String phrase, TextPaint paint, int width) {
        return StaticLayout.Builder.obtain(phrase, 0, phrase.length(), paint, width)
                .setAlignment(Layout.Alignment.ALIGN_CENTER)
                .setIncludePad(false)
                .setMaxLines(3)
                .setEllipsize(TextUtils.TruncateAt.END)
                .build();
    }

    private static void publish(ContentResolver resolver, Bitmap photo, String filename) throws IOException {
        ContentValues values = new ContentValues();
        values.put(MediaStore.Images.Media.DISPLAY_NAME, filename);
        values.put(MediaStore.Images.Media.MIME_TYPE, "image/jpeg");
        values.put(MediaStore.Images.Media.RELATIVE_PATH, Environment.DIRECTORY_PICTURES + "/Thoughtss");
        values.put(MediaStore.Images.Media.IS_PENDING, 1);
        Uri uri = resolver.insert(MediaStore.Images.Media.getContentUri(MediaStore.VOLUME_EXTERNAL_PRIMARY), values);
        if (uri == null) {
            throw new IOException("MediaStore did not create an image");
        }

        boolean saved = false;
        try {
            try (OutputStream stream = resolver.openOutputStream(uri)) {
                if (stream == null || !photo.compress(Bitmap.CompressFormat.JPEG, 94, stream)) {
                    throw new IOException("JPEG write failed");
                }
            }
            values.clear();
            values.put(MediaStore.Images.Media.IS_PENDING, 0);
            saved = resolver.update(uri, values, null, null) == 1;
            if (!saved) {
                throw new IOException("MediaStore did not publish the image");
            }
        } finally {
            if (!saved) {
                resolver.delete(uri, null, null);
            }
        }
    }

    private static void publishLegacy(Context context, Bitmap photo, String filename) throws IOException {
        File pictures = Environment.getExternalStoragePublicDirectory(Environment.DIRECTORY_PICTURES);
        File album = new File(pictures, "Thoughtss");
        if (!album.mkdirs() && !album.isDirectory()) {
            throw new IOException("Unable to create the Thoughtss album");
        }
        File target = new File(album, filename);
        File temporary = File.createTempFile(".thoughtss-", ".tmp", album);
        try {
            try (OutputStream stream = new FileOutputStream(temporary)) {
                if (!photo.compress(Bitmap.CompressFormat.JPEG, 94, stream)) {
                    throw new IOException("JPEG write failed");
                }
            }
            if (!temporary.renameTo(target)) {
                throw new IOException("Unable to publish the photo");
            }
        } finally {
            temporary.delete();
        }
        MediaScannerConnection.scanFile(context, new String[]{target.getPath()}, new String[]{"image/jpeg"}, null);
    }
}
