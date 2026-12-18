# Thoughtss Test 1.4.5-test

Эта папка содержит исходники самостоятельного Android-приложения. В Unity открывают корень репозитория. Все команды ниже запускаются из папки AndroidTest.

## Файлы

- [Game.java](app/src/Game.java) управляет экранами, разрешениями, выбором реплик, прогрессом и временными поправками.
- [Preview.java](app/src/Preview.java) получает кадры ARCore, выравнивает лицо, выводит изображение и размещает облако.
- [Vision.androidlib](../Assets/Thoughtss/Vision.androidlib) содержит общую модель, Java-код и лицензии.
- [generate.py](app/generate.py) при сборке подготавливает Java-версию резервного классификатора по FaceReactions.cs, адаптирует PhotoGallery.java и копирует MemePhrases.json в каталог сборки. Скрипт рассчитан на текущую структуру этих файлов.

## Сборка APK в Linux

Потребуются Python 3, JDK 21, Android SDK Platform 35, Build Tools 36.0.0, Git LFS и загруженные файлы проекта. В переменной ANDROID_HOME укажите каталог SDK.

```bash
mkdir -p model
curl -fL https://dl.google.com/dl/android/maven2/com/google/ar/core/1.49.0/core-1.49.0.aar -o core.aar
curl -fL https://repo.maven.apache.org/maven2/com/microsoft/onnxruntime/onnxruntime-android/1.22.0/onnxruntime-android-1.22.0.aar -o model/ort.aar
export BT="$ANDROID_HOME/build-tools/36.0.0"
export ANDROID_JAR="$ANDROID_HOME/platforms/android-35/android.jar"
bash build.sh
```

Сборка проверяет контрольные суммы AAR при распаковке и SHA-256 модели. Результат появится в `output/Thoughtss-Test-1.4.5.apk`. Скрипт создаёт локальный ключ подписи в `keys/`. Ключ ранее установленной сборки хранится отдельно. APK с другим ключом Android не сможет установить как обновление поверх этой сборки.

## Проверки

Для тестов фильтра и сравнения резервного алгоритма в C# и Java нужны Mono, mcs, JDK 21 и Python 3.

```bash
bash compare/run.sh
```

Проверки повторяют последовательности изменений координат сетки, переходов между реакциями, сброса и применения поправок. Сравнение двух реализаций резервного алгоритма не измеряет точность нейросети.

Для отдельных настольных тестов PhotoTest и Replay дополнительно нужны ONNX Runtime Java 1.22.0 и тестовые данные. Каждый набор содержит по восемь пар файлов на класс. Имена идут от `0_0` до `6_7` в порядке Neutral, Smile, Surprise, Anger, Sadness, Fear, Disgust. В `.buf` хранятся 320 × 320 пикселей RGBA, в `.points` — пять точек YuNet, десять чисел float32 little endian. Пользовательские снимки, тестовые фотографии и ключи в репозиторий не входят.
